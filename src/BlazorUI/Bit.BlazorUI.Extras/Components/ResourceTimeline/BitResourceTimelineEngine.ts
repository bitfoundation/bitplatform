namespace BitBlazorUI {
    // bit-trim: on-demand
    // Rendering-agnostic engine for the BitResourceTimeline component.
    //
    // The engine owns all timeline behavior - data and hierarchy indexing,
    // scroll/zoom and virtual-scroll math, pointer/keyboard interaction,
    // hit-testing, selection, editing, tooltips, on-demand (windowed) loading and
    // the .NET interop surface. What it does NOT do is paint: every frame it
    // builds a viewport-culled scene (a plain display list, see buildScene) and
    // hands it to a pluggable renderer (canvas, SVG or HTML - the registry the
    // engine is created with names them).
    //
    // The renderer contract (ResourceTimelineRenderer, BitResourceTimelineTypes.ts):
    //   surface            root element; the engine binds pointer/wheel events to
    //                      it and drives its cursor. Created inside the wrapper.
    //   resize(cssW, cssH) the viewport size changed; size the surface to match.
    //   render(scene)      paint one frame from the scene.
    //   dispose()          remove the surface and release resources.
    // Renderers receive a host object ({ requestRender, paintNow, getImage }) for
    // async needs such as icon images finishing loading.

    // Consecutive render failures logged before the engine goes quiet about them.
    const MAX_RENDER_ERROR_LOGS = 3;

    // Longest whenRendered() waits for a paint before it resolves anyway (see there).
    const WHEN_RENDERED_TIMEOUT_MS = 1000;

    // Hidden bars listed individually in a +N marker's tooltip before the rest are
    // summarized as a count.
    const MAX_OVERFLOW_TOOLTIP_BARS = 8;

    // Upper bound on cached bar-icon images. Icons are drawn from a small, stable
    // set in practice; the cap only matters for hosts that mint per-bar image URLs,
    // where an unbounded cache would grow without limit.
    const MAX_IMAGE_CACHE = 256;

    // Room, in pixels, a resource's name takes from the height of its row while it
    // is held in view (see _buildResourceAxisScene).
    const ROW_NAME_HEIGHT = 20;

    // Pixels two texts of a bar may overlap by before they count as colliding, for
    // the rounding between times and pixels.
    const TEXT_TOLERANCE = 0.5;

    // Window in which a second still click is treated as a double-click. Matches
    // the typical OS default; distance uses config.dragThreshold.
    const DBLCLICK_MS = 500;

    // The default zoom bounds, in pixels per hour, which also stand in for a
    // configured bound that is not a positive number (see _updateScale).
    const DEFAULT_MIN_PIXELS_PER_HOUR = 0.25;
    const DEFAULT_MAX_PIXELS_PER_HOUR = 1200;

    // Shared empty row index, returned for resources with no allocations so hot
    // scan paths never have to null-check. Never mutated.
    const EMPTY_ROW_INDEX = Object.freeze({
        items: Object.freeze([]), maxStartEdgeMs: 0, maxSpanMs: 0
    }) as unknown as ResourceTimelineRowIndex;

    // Lane clearance used when stackLabelClearance is off: stacked bars then sit
    // barMargin apart, as they always did.
    const NO_CLEARANCE = Object.freeze({ above: 0, below: 0 });

    function newEdgeLabels(): ResourceTimelineEdgeLabels {
        return { hideStart: false, shareEnd: false, anchorTime: 0, before: null, beforeTime: 0 };
    }

    // Edge-label state of a bar whose start/end labels are drawn as they are:
    // every bar while collapseMatchingEdgeLabels is off, and every bar it leaves
    // alone while it is on.
    const NO_EDGE: ResourceTimelineEdgeLabels = Object.freeze(newEdgeLabels());

    // The state of a bar that draws neither of the two: what its other texts are
    // laid out with to find whether one of them is where a merged label would go.
    const NO_EDGE_TEXTS: ResourceTimelineEdgeLabels = Object.freeze({ ...newEdgeLabels(), hideStart: true, shareEnd: true });

    // Edge labels that only stand in for a missing value. Two of them meeting
    // say nothing in common, so they are never collapsed into one. Besides these
    // words (compared upper-cased), any label without a letter or a digit - a
    // dash, a run of them, a question mark, an ellipsis - is one too.
    const EDGE_LABEL_PLACEHOLDERS = Object.freeze(['N/A', 'NA', 'TBD', 'TBA', 'TBC', 'UNKNOWN', 'NONE', 'NULL']);
    const EDGE_LABEL_HAS_WORD = /[\p{L}\p{N}]/u;

    // The steps the date row (the top row of the time axis) can take, finest
    // first. Each is a run of `n` calendar units, labelled in one of the zoned
    // time's formats; the row takes the first whose shortest period still fits
    // its widest label (see _dateRowTier), so it thins from one label a day to
    // every other day, weeks, months, quarters and years as the zoom drops,
    // rather than piling a label per day on top of each other. `minHours` is the
    // shortest real length of a period: a 23-hour DST day, a 28-day February,
    // a 90-day first quarter, a 181-day first half, a 365-day year.
    const DATE_ROW_TIERS: readonly ResourceTimelineDateRowTier[] = Object.freeze([
        { unit: 'day', n: 1, format: 'date', minHours: 23 },
        { unit: 'day', n: 1, format: 'short', minHours: 23 },
        { unit: 'day', n: 2, format: 'short', minHours: 47 },
        { unit: 'week', n: 1, format: 'short', minHours: 7 * 24 - 1 },
        { unit: 'week', n: 2, format: 'short', minHours: 14 * 24 - 1 },
        { unit: 'month', n: 1, format: 'month', minHours: 28 * 24 - 1 },
        { unit: 'month', n: 3, format: 'month', minHours: 90 * 24 - 1 },
        { unit: 'month', n: 6, format: 'month', minHours: 181 * 24 - 1 },
        { unit: 'year', n: 1, format: 'year', minHours: 365 * 24 - 1 },
        { unit: 'year', n: 2, format: 'year', minHours: 2 * 365 * 24 - 1 },
        { unit: 'year', n: 5, format: 'year', minHours: 5 * 365 * 24 - 1 },
        { unit: 'year', n: 10, format: 'year', minHours: 10 * 365 * 24 - 1 },
        { unit: 'year', n: 50, format: 'year', minHours: 50 * 365 * 24 - 1 },
        { unit: 'year', n: 100, format: 'year', minHours: 100 * 365 * 24 - 1 }
    ] as ResourceTimelineDateRowTier[]);

    // Space kept between a date-row label and the edges of its period.
    const DATE_LABEL_PADDING = 6;

    // Space kept between an hour label moved in from an edge of the time axis
    // and that edge, and between it and the label next to it.
    const HOUR_LABEL_PADDING = 2;
    const HOUR_LABEL_GAP = 4;

    // Least distance between two hour ticks, and the narrowest day the hour row
    // still shows ticks on.
    const HOUR_LABEL_SPACING = 44;
    const HOUR_LABEL_MIN_DAY = 48;

    // How far past an edge of the time axis a tick is still taken to be on it: the
    // scroll offset is rounded, and so is the position of a time.
    const HOUR_TICK_TOLERANCE = 1;

    // Space kept between a shortened resource name and the end of the resource
    // column. A whole name may take the column up to its border.
    const RESOURCE_NAME_PADDING = 4;
    const RESOURCE_AXIS_BORDER = 1;

    // The fitted names kept at once (see _fitLabel): resizing the column fits every
    // name in view again at each of its widths.
    const MAX_FITTED_LABELS = 2000;

    // The fonts whose loading is watched for on every frame (see _fontsChanged).
    const MAX_FONT_PROBES = 16;

    // The zoned time's formatter of each date-row format: the one map both the
    // labels drawn (_buildTimeAxisScene) and the widths a tier is chosen from
    // (_dateRowLabelWidth) go through, so the two can never disagree.
    const DATE_ROW_FORMATS: { readonly [format: string]: (time: ResourceTimelineZonedTime, ts: number) => string } = Object.freeze({
        date: (time: ResourceTimelineZonedTime, ts: number) => time.formatDate(ts),
        short: (time: ResourceTimelineZonedTime, ts: number) => time.formatShortDate(ts),
        month: (time: ResourceTimelineZonedTime, ts: number) => time.formatMonth(ts),
        year: (time: ResourceTimelineZonedTime, ts: number) => time.formatYear(ts)
    });

    // Line box a bar label occupies, as a multiple of its font's pixel size, and
    // the size assumed when barLabelFont carries no px size to read.
    const LABEL_LINE_HEIGHT_RATIO = 1.2;
    const DEFAULT_LABEL_FONT_SIZE = 11;

    // The pixel size of a CSS font shorthand, or null when its size is not in
    // px (a keyword, rem, em, %). The size is the length that stands on its own
    // or before a `/line-height`, so a line height in px ("0.75rem/24px") is
    // never read as the size.
    function fontPxSize(font: string): number | null {
        const match = /(?:^|\s)(\d*\.?\d+)px(?=\s|\/|$)/.exec(font);
        return match ? parseFloat(match[1]) : null;
    }

    // A CSS font shorthand with its size in px multiplied by `scale`, or null when
    // the size is not in px (see fontPxSize).
    function scaledFont(font: string, scale: number): string | null {
        const size = fontPxSize(font);
        if (size === null) return null;
        return font.replace(/(^|\s)\d*\.?\d+px(?=\s|\/|$)/, (_, lead: string) => lead + size * scale + 'px');
    }

    // The characters of a text as they are read (an emoji with its variation
    // selector, a letter with its vowel sign), or its code points where there is no
    // Intl.Segmenter.
    let graphemes: any;
    function splitGraphemes(text: string): string[] {
        if (graphemes === undefined) {
            const segmenter = (Intl as any).Segmenter;
            graphemes = typeof segmenter === 'function' ? new segmenter(undefined, { granularity: 'grapheme' }) : null;
        }
        if (graphemes === null) return Array.from(text);
        return Array.from(graphemes.segment(text), (s: any) => s.segment as string);
    }

    // The built-in colors: the lowest layer of config.colors, under the colors of
    // the theme in force (setTheme) and every color the options have set.
    const DEFAULT_COLORS: { readonly [key: string]: string } = {
        contentBg: '#ffffff',
        axisBg: '#f8f9fa',
        axisBorder: '#dee2e6',
        tick: '#adb5bd',
        label: '#495057',
        // The hour labels of the local (time zone) and the UTC hour rows, which
        // follow the label color unless set apart (see _resolveHourLabelColors).
        localHourLabel: '#495057',
        utcHourLabel: '#495057',
        dateLabel: '#212529',
        grid: '#e9ecef',
        bar: '#74c0fc',
        barSelected: '#4dabf7',
        barSelectedBorder: '#1971c2',
        barLabel: '#495057',
        now: '#e03131',
        selectionFill: 'rgba(77, 171, 247, 0.18)',
        selectionBorder: '#4dabf7',
        // Keyboard focus ring drawn around the focused bar.
        focus: '#1971c2',
        // Hover tooltip background/text.
        tooltipBg: '#212529',
        tooltipText: '#ffffff',
        nonWorking: 'rgba(0, 0, 0, 0.06)'
    };

    // The colors of the hour rows, each falling back to the label color (see
    // _resolveHourLabelColors).
    const HOUR_LABEL_COLORS = ['localHourLabel', 'utcHourLabel'];

    // The family every built-in font is drawn in, and the built-in fonts - the
    // ones a theme's font family stands in for while no option has set them (see
    // setTheme), which keeps their weight and size.
    const DEFAULT_FONT_FAMILY = 'sans-serif';
    const DEFAULT_FONTS: { readonly [key: string]: string } = {
        barLabelFont: '11px sans-serif',
        dateLabelFont: '12px sans-serif',
        hourLabelFont: '12px sans-serif',
        resourceLabelFont: '13px sans-serif',
        resourceGroupFont: 'bold 13px sans-serif',
        resourceChevronFont: '10px sans-serif'
    };

    // Everything the engine says to the user - the live-region announcements, the
    // built-in tooltips, the drag readout and the splitter's accessible name - as
    // the defaults of the strings option. A string ending in Format is a .NET-style
    // composite format string (see _text).
    const DEFAULT_STRINGS: { readonly [key: string]: string } = {
        // Alt+arrow on a locked bar.
        barLocked: 'Bar is locked',
        // Escape cleared the selection.
        selectionCleared: 'Selection cleared',
        // Keyboard focus on a row without bars: {0} the resource name.
        emptyRowFormat: '{0}, no allocations',
        // Keyboard focus on a bar: {0} the resource name, {1} the start, {2} the end.
        focusedBarFormat: '{0}: {1} to {2}',
        // The same for a bar with a label: {0} the resource name, {1} the label,
        // {2} the start, {3} the end.
        focusedLabeledBarFormat: '{0}: {1}, {2} to {3}',
        // A focused bar that is selected: {0} the announcement of the bar above.
        selectedBarFormat: '{0}, selected',
        // Keyboard edits: {0} the new start, {1} the new end.
        resizedFormat: 'Resized: {0} to {1}',
        movedFormat: 'Moved: {0} to {1}',
        // A keyboard move to another row: {0} the resource name, {1} the start, {2} the end.
        movedToResourceFormat: 'Moved to {0}: {1} to {2}',
        // An edit the host refused, or one the allowOverlap option refused.
        editRefused: 'Edit refused',
        editRefusedOverlap: 'Edit refused: overlaps another allocation',
        // A group row was collapsed or expanded.
        groupCollapsed: 'Collapsed group',
        groupExpanded: 'Expanded group',
        // Clipboard and delete: {0} the number of bars.
        copiedFormat: 'Copied {0}',
        pastedFormat: 'Pasted {0}',
        deletedFormat: 'Deleted {0}',
        deleteRefused: 'Delete refused',
        // The accessible name of the resource-column splitter.
        resizeResourceColumn: 'Resize resource column',
        // A time range in a tooltip and in the drag readout: {0} the start, {1} the end.
        timeRangeFormat: '{0} – {1}',
        // The first line of a +N marker's tooltip: {0} the number of hidden bars
        // (the singular one is used for exactly one).
        hiddenAllocationFormat: '{0} hidden allocation',
        hiddenAllocationsFormat: '{0} hidden allocations',
        // A hidden bar listed in it: {0} its label, {1} its time range.
        hiddenAllocationItemFormat: '{0} · {1}',
        // The last line of a long list: {0} the number of bars left out.
        moreHiddenAllocationsFormat: '… and {0} more'
    };

    // ---- Shapes ----
    //
    // What crosses the interop boundary is typed after the .NET models it is
    // serialized from (camelCased, times as Unix milliseconds). The content-pane
    // coloring specs (surface, axisLines) and the per-frame scene are left loose:
    // they are read defensively, key by key, and the scene is a display list the
    // renderers own the reading of (see BitResourceTimelineTypes.ts).

    /** A bar, as BitResourceTimelineAllocation is serialized. */
    export interface ResourceTimelineAllocation {
        id: string;
        resourceId: string;
        startTime: number;
        endTime: number;
        color?: string | null;
        height?: number | null;
        texts?: ResourceTimelineBarTexts | null;
        placedTexts?: ResourceTimelineBarPlacedText[] | null;
        tooltip?: string | null;
        startBar?: ResourceTimelineEdgeBar | null;
        endBar?: ResourceTimelineEdgeBar | null;
        icons?: ResourceTimelineBarIcon[] | null;
        sections?: ResourceTimelineBarSection[] | null;
        data?: any;
        locked?: boolean;
        className?: string | null;
    }

    /** A text around a bar, as BitResourceTimelineBarText is serialized; offsets in pixels. */
    export interface ResourceTimelineBarText {
        text?: string | null;
        color?: string | null;
        font?: string | null;
        offsetX?: number | null;
        offsetY?: number | null;
    }

    /** The texts around a bar, one per position, as BitResourceTimelineBarTexts is serialized. */
    export interface ResourceTimelineBarTexts {
        topStart?: ResourceTimelineBarText | null;
        topCenter?: ResourceTimelineBarText | null;
        topEnd?: ResourceTimelineBarText | null;
        start?: ResourceTimelineBarText | null;
        end?: ResourceTimelineBarText | null;
        bottomStart?: ResourceTimelineBarText | null;
        bottomCenter?: ResourceTimelineBarText | null;
        bottomEnd?: ResourceTimelineBarText | null;
        topBefore?: ResourceTimelineBarText | null;
        topAfter?: ResourceTimelineBarText | null;
        bottomBefore?: ResourceTimelineBarText | null;
        bottomAfter?: ResourceTimelineBarText | null;
    }

    /**
     * A text at a point of its own around a bar or a section, as
     * BitResourceTimelineBarPlacedText is serialized. `time` is in unix milliseconds
     * and wins over `percent`; both place it along the top and bottom sides alone.
     */
    export interface ResourceTimelineBarPlacedText {
        text?: string | null;
        color?: string | null;
        font?: string | null;
        offsetX?: number | null;
        offsetY?: number | null;
        side?: string | null;
        align?: string | null;
        time?: number | null;
        percent?: number | null;
    }

    /** The positions of ResourceTimelineBarTexts, in the order the first one that has a text names its bar. */
    const BAR_TEXT_LABEL_ORDER: readonly (keyof ResourceTimelineBarTexts)[] = [
        'topCenter', 'topStart', 'topEnd', 'start', 'end', 'bottomCenter', 'bottomStart', 'bottomEnd'
    ];

    /** The positions past the ends of the bar on its top and bottom lines, which name it after the ones above. */
    const BAR_TEXT_CORNERS: readonly (keyof ResourceTimelineBarTexts)[] = [
        'topBefore', 'topAfter', 'bottomBefore', 'bottomAfter'
    ];

    /** Every position of a section's texts, in the order they take the room there is. */
    const SECTION_TEXT_ORDER: readonly (keyof ResourceTimelineBarTexts)[] = [...BAR_TEXT_LABEL_ORDER, ...BAR_TEXT_CORNERS];

    // The text of a bar, or of a section, at a position, or null when it has none
    // there (or an empty one): what every reader of the texts goes through.
    function barText(owner: ResourceTimelineAllocation | ResourceTimelineBarSection, position: keyof ResourceTimelineBarTexts): ResourceTimelineBarText | null {
        const texts = owner.texts;
        if (!texts) return null;
        const t = texts[position];
        return t && t.text ? t : null;
    }

    // The text of a bar's label: the first of its texts in BAR_TEXT_LABEL_ORDER,
    // then at its corners, then of its placed ones.
    function barTextLabel(alloc: ResourceTimelineAllocation): string {
        if (alloc.texts) {
            for (const position of BAR_TEXT_LABEL_ORDER) {
                const t = barText(alloc, position);
                if (t) return String(t.text);
            }
            for (const position of BAR_TEXT_CORNERS) {
                const t = barText(alloc, position);
                if (t) return String(t.text);
            }
        }
        if (alloc.placedTexts) {
            for (const t of alloc.placedTexts) {
                if (t && t.text) return String(t.text);
            }
        }
        return '';
    }

    // Whether a bar, or a section, has a text at one of `positions`, or a placed one.
    function hasTextAt(owner: ResourceTimelineAllocation | ResourceTimelineBarSection, positions: readonly (keyof ResourceTimelineBarTexts)[]): boolean {
        if (owner.texts) {
            for (const position of positions) {
                if (barText(owner, position) !== null) return true;
            }
        }
        if (owner.placedTexts) {
            for (const t of owner.placedTexts) {
                if (t && t.text) return true;
            }
        }
        return false;
    }

    // Whether a bar has texts drawn around one of its sections.
    function hasSectionTexts(alloc: ResourceTimelineAllocation): boolean {
        if (!alloc.sections) return false;
        for (const section of alloc.sections) {
            if (section && hasTextAt(section, SECTION_TEXT_ORDER)) return true;
        }
        return false;
    }

    // Whether a bar has any text besides the eight of BAR_TEXT_LABEL_ORDER: at its
    // corners, placed, or around a section. Those are laid out after the eight, by
    // _layExtraTexts, and a bar without them never gets there.
    function hasExtraTexts(alloc: ResourceTimelineAllocation): boolean {
        return hasTextAt(alloc, BAR_TEXT_CORNERS) || hasSectionTexts(alloc);
    }

    function textSide(position: keyof ResourceTimelineBarTexts): ResourceTimelineTextSide {
        if (position === 'start' || position === 'end') return position;
        return position.startsWith('top') ? 'top' : 'bottom';
    }

    // The texts hasExtraTexts asks about, in the order they take the room there is:
    // the bar's own ones, then those of each section.
    function extraTexts(alloc: ResourceTimelineAllocation): ResourceTimelineExtraText[] {
        const found: ResourceTimelineExtraText[] = [];
        const collect = (owner: ResourceTimelineAllocation | ResourceTimelineBarSection, section: ResourceTimelineBarSection | null,
            positions: readonly (keyof ResourceTimelineBarTexts)[]) => {
            for (const position of positions) {
                const t = barText(owner, position);
                if (t !== null) found.push({ t, section, position, side: textSide(position) });
            }
            for (const t of owner.placedTexts || []) {
                if (!t || !t.text) continue;
                const side = String(t.side || 'top').toLowerCase();
                found.push({ t, section, position: null, side: side === 'bottom' || side === 'start' || side === 'end' ? side : 'top' });
            }
        };
        collect(alloc, null, BAR_TEXT_CORNERS);
        for (const section of alloc.sections || []) {
            if (section) collect(section, section, SECTION_TEXT_ORDER);
        }
        return found;
    }

    // The blank part of a label's line, above and below its glyphs.
    function textLeading(metrics: ResourceTimelineLabelMetrics): number {
        return Math.max(0, metrics.lineHeight - metrics.fontSize);
    }

    // A right-to-left letter (Hebrew, Arabic and the scripts around them) ahead of
    // any other letter or digit, and all that follows it up to the first
    // left-to-right letter.
    const RTL_OPENING = /^[^\p{L}\p{N}]*[\u0590-\u08FF\uFB1D-\uFDFF\uFE70-\uFEFF](?:[\u0590-\u08FF\uFB1D-\uFDFF\uFE70-\uFEFF]|[^\p{L}])*/u;

    // A text whose first, or whose last, letter is of a right-to-left script (the ones
    // above, or one outside the Basic Multilingual Plane, like Adlam), and the mark
    // that has what stands before it read as part of such a text. The Arabic digits
    // are no letters: after a Latin word they are read on from it.
    const RTL_START = /^\P{L}*(?=\p{L})[\u0590-\u08FF\uFB1D-\uFDFF\uFE70-\uFEFF\u{10800}-\u{10FFF}\u{1E800}-\u{1EFFF}]/u;
    const RTL_ENDING = /(?=\p{L})[\u0590-\u08FF\uFB1D-\uFDFF\uFE70-\uFEFF\u{10800}-\u{10FFF}\u{1E800}-\u{1EFFF}]\P{L}*$/u;
    const RTL_MARK = '\u200F';

    // The part a text opens with that reads right to left: drawn as one block,
    // which begins at its right end. Empty for a text that opens left to right.
    function rtlOpening(text: string): string {
        const match = RTL_OPENING.exec(text);
        return match === null ? '' : match[0].replace(/[^\p{L}\p{N}]+$/u, '');
    }

    // Whether a bar has any text to draw around it.
    function hasBarTexts(alloc: ResourceTimelineAllocation): boolean {
        return barTextLabel(alloc) !== '' || hasSectionTexts(alloc);
    }

    /** A delay bar drawn before the start or after the end of a bar; duration in milliseconds. */
    export interface ResourceTimelineEdgeBar {
        duration: number;
        color?: string | null;
    }

    export interface ResourceTimelineBarIcon {
        source: string;
        position?: string | null;
        inside?: boolean;
        size?: number | null;
    }

    export interface ResourceTimelineBarSection {
        startTime?: number | null;
        endTime?: number | null;
        startPercent?: number | null;
        endPercent?: number | null;
        backgroundColor?: string | null;
        borderColor?: string | null;
        foregroundColor?: string | null;
        text?: string | null;
        textPosition?: string | null;
        icon?: string | null;
        iconPosition?: string | null;
        iconSize?: number | null;
        texts?: ResourceTimelineBarTexts | null;
        placedTexts?: ResourceTimelineBarPlacedText[] | null;
    }

    export type ResourceTimelineTextSide = 'top' | 'bottom' | 'start' | 'end';

    /** A text of a bar besides its eight fixed ones (see extraTexts); `position` is null for a placed one. */
    export interface ResourceTimelineExtraText {
        t: ResourceTimelineBarText | ResourceTimelineBarPlacedText;
        section: ResourceTimelineBarSection | null;
        position: keyof ResourceTimelineBarTexts | null;
        side: ResourceTimelineTextSide;
    }

    /** Where _layExtraTexts puts one of them: its anchor from the bar's top start corner, and how far it is moved off it. */
    export interface ResourceTimelineLaidText {
        t: ResourceTimelineBarText;
        x: number;
        y: number;
        align: 'left' | 'center' | 'right';
        baseline: 'top' | 'middle' | 'bottom';
        shift: number;
    }

    /** A resource row's resource, as BitResourceTimelineResource is serialized. */
    export interface ResourceTimelineResource {
        id: string;
        name: string;
        parentId?: string | null;
        collapsed?: boolean;
        background?: string | null;
        lineColor?: string | null;
    }

    /**
     * config.groupSeparators resolved (see _separatorSpec), kept with the row
     * metrics it sized. Thicknesses in pixels; a null color is Colors.AxisBorder,
     * read when the scene is built so a change of colors alone needs no relayout.
     */
    export interface ResourceTimelineSeparatorSpec {
        total: number;
        maxDepth: number;
        background: string | null;
        borderColor: string | null;
        inResourceAxis: boolean;
        /** The strips that paint one separator, from its top down. */
        parts: ResourceTimelineSeparatorPart[];
    }

    /**
     * A strip of a group separator, `offset` pixels below its top: the band
     * (border false) or a part of a border, solid or with dash set dashed.
     */
    export interface ResourceTimelineSeparatorPart {
        offset: number;
        height: number;
        border: boolean;
        dash: number;
        dashGap: number;
    }

    /** A visible row of the flattened resource hierarchy. */
    export interface ResourceTimelineRow {
        resource: ResourceTimelineResource;
        depth: number;
        hasChildren: boolean;
    }

    /** The allocations of one resource row, sorted by startTime, with the bounds its scans need. */
    export interface ResourceTimelineRowIndex {
        items: ResourceTimelineAllocation[];
        maxStartEdgeMs: number;
        maxSpanMs: number;
        maxCluster?: ResourceTimelineCluster | null;
        // Whether two successive bars of the row could have their edge labels
        // merged by collapseMatchingEdgeLabels at some zoom (they do not overlap
        // and their facing labels match). Independent of the zoom, so a zoom only
        // has to redo the rows that have one (see _syncLanesToScale).
        edgePairs?: boolean;
        // Upper bound, in pixels, on how far the texts and icons of any bar of the
        // row reach past its ends, and the decoration generation it was measured
        // in (see _rowTextReach).
        textReach?: number;
        textReachGen?: number;
    }

    /** A run of transitively overlapping bars of a row, stacked in lanes. */
    export interface ResourceTimelineCluster {
        // Tallest explicit bar height of each lane, 0 for none, and whether a bar
        // of the lane has the default one (see _laneBarHeight).
        laneHeights: number[];
        laneDefaults: boolean[];
        laneAbove: number[];
        laneBelow: number[];
        // The room its row has to have above and below the stack: the tallest
        // `rowAbove` of the bars of its first lane and `rowBelow` of its last one
        // (see ResourceTimelineDecorationBox). The bars of the lanes in between
        // have theirs in the room between the lanes.
        rowAbove: number;
        rowBelow: number;
        offsets: number[] | null;
        key: number | null;
        overflow: ResourceTimelineAllocation[];
        // The times between which the drawn bars of the cluster claim their lanes.
        leadStart: number;
        trailEnd: number;
    }

    /** Where a bar sits in its cluster; overflow when the lane cap hid it. */
    export interface ResourceTimelineLaneInfo {
        cluster: ResourceTimelineCluster | null;
        lane: number;
        overflow?: boolean;
    }

    /** How far a bar's labels and icons reach around it, in pixels. */
    export interface ResourceTimelineDecorationBox {
        gen: number;
        // The times of the bar it was measured at, which decide what sections it has
        // (see _sectionSpan).
        startTime: number;
        endTime: number;
        above: number;
        below: number;
        left: number;
        right: number;
        width: number;
        // The part of `left`/`right` taken by the icons drawn outside that end of
        // the bar, which the edge label there is pushed beyond. The rest is the
        // label itself, which collapseMatchingEdgeLabels may draw elsewhere.
        startIcons: number;
        endIcons: number;
        // Tallest of those icons at each end.
        startIconHeight: number;
        endIconHeight: number;
        // Distance from the bar to its lines of top and bottom texts, past the
        // icons drawn above and below it - and, under alwaysShowBarTexts, past
        // the ones drawn on the bar where they are higher than it.
        aboveRun: number;
        belowRun: number;
        // The same on a bar drawn without its icons.
        bareAbove: number;
        bareBelow: number;
        // Height of the lines the texts of the bar's sections have to themselves
        // between those and the bar, under stackOnLabelCollision with
        // stackLabelClearance; else 0, and they share the bar's own lines. Part of
        // `aboveRun`/`belowRun`.
        sectionAbove: number;
        sectionBelow: number;
        // `above` and `below` where the bar has a second line of texts on that side,
        // or one moved out past the texts beside it, else 0: what a row whose
        // padding, meant for one line next to the bar, is too short for grows by.
        rowAbove: number;
        rowBelow: number;
        // Width of the icon group drawn centered on the bar ('center' icons), which
        // overhangs both its ends on the center line once wider than the bar.
        centerIcons: number;
        // Widest of the top and bottom texts aligned with the bar's start edge,
        // which overhang its end once wider than the bar, and of the ones aligned
        // with its end edge, which overhang its start.
        startAligned: number;
        endAligned: number;
    }

    /**
     * How a bar's start/end labels are drawn when collapseMatchingEdgeLabels
     * merges them with a neighbour's: the start label hidden (the bar before
     * draws it), or the end label drawn once, centered at `anchorTime` in the
     * gap before the next bar. A bar whose start label is hidden has the one drawn
     * instead of it, the end label of the bar before, as `before`, centered at
     * `beforeTime`.
     */
    export interface ResourceTimelineEdgeLabels {
        hideStart: boolean;
        shareEnd: boolean;
        anchorTime: number;
        before: ResourceTimelineBarText | null;
        beforeTime: number;
    }

    export interface ResourceTimelineLabelMetrics {
        gen: number;
        gap: number;
        fontSize: number;
        lineHeight: number;
        iconSize: number;
    }

    /**
     * How the texts of one bar are set apart from each other (see
     * _arrangeTexts): how far each moves sideways from its anchor, and how far
     * they then reach before the bar's start (`lead`) and past its end (`trail`),
     * all in pixels.
     */
    export interface ResourceTimelineTextArrangement {
        lead: number;
        trail: number;
        topStart: number;
        topEnd: number;
        bottomStart: number;
        bottomEnd: number;
        start: number;
        end: number;
    }

    /**
     * Where the scene anchors the texts of a bar: the top and bottom ones in
     * pixels from the bar's start, and the room its icons take as they are drawn,
     * fitted to their images, under the names ResourceTimelineDecorationBox gives
     * the room their boxes take.
     */
    export interface ResourceTimelineTextAnchors {
        aboveRun: number;
        belowRun: number;
        startIcons: number;
        endIcons: number;
        startIconHeight: number;
        endIconHeight: number;
        topStart: number;
        topCenter: number;
        topEnd: number;
        bottomStart: number;
        bottomCenter: number;
        bottomEnd: number;
    }

    /** The time a bar paints over beyond its own span, in milliseconds. */
    export interface ResourceTimelineSpan {
        lead: number;
        trail: number;
    }

    /**
     * A section's centered group placed off the section's center on the bar's
     * center line - by stickyBarLabels, or to clear the section's edge items:
     * its icon and text nodes, the group's width and center, and the room
     * [lo, hi] it may move within, kept so the bar's center icons can move it
     * aside (see _avoidCenteredSections).
     */
    export interface ResourceTimelineCenteredSection {
        icon: any;
        text: any;
        width: number;
        center: number;
        lo: number;
        hi: number;
    }

    export interface ResourceTimelineTimeRange {
        start: number;
        end: number;
    }

    /** One step of the date row: a run of `n` calendar units and the format its label is in (see DATE_ROW_TIERS). */
    export interface ResourceTimelineDateRowTier {
        unit: 'day' | 'week' | 'month' | 'year';
        n: number;
        format: 'date' | 'short' | 'month' | 'year';
        minHours: number;
    }

    /** One column stripe of the content pane, culled to the viewport. */
    export interface ResourceTimelineStripe {
        x: number;
        width: number;
        color: string;
        key: number;
        // The instant the stripe starts at (before culling to the viewport).
        ts: number;
    }

    export interface ResourceTimelineColumnStripes {
        stripes: ResourceTimelineStripe[];
        unit: string;
        colors: string[];
        span: number;
        offset: number;
    }

    /** A +N marker's hit box, and the bars behind it. */
    export interface ResourceTimelineOverflowHit {
        x: number;
        y: number;
        width: number;
        height: number;
        ids: string[];
        bars: ResourceTimelineAllocation[];
    }

    /** What a surface point sits on (see _pointerHit). */
    export interface ResourceTimelinePointerHit {
        area: string;
        allocId: string | null;
        overflowIds: string[] | null;
        resourceId: string | null;
        time: number | null;
        x: number;
        y: number;
    }

    /** A rubber-band (marquee) drag, in content coordinates. */
    export interface ResourceTimelineMarqueeDrag {
        pointerId: number;
        additive: boolean;
        range: boolean;
        startX: number;
        startY: number;
        currentX: number;
        currentY: number;
        baseSelection: Set<string>;
        moved: boolean;
    }

    /** A selected bar moved along with the one being dragged. */
    export interface ResourceTimelineEditCompanion {
        alloc: ResourceTimelineAllocation;
        origStart: number;
        origEnd: number;
        origResourceId: string;
        origResourceIndex: number;
    }

    /** An in-progress pointer edit: a move, a resize of one end, or a create. */
    export interface ResourceTimelineEditGesture {
        pointerId: number;
        mode: string;
        alloc: ResourceTimelineAllocation;
        additive: boolean;
        range?: boolean;
        origStart: number;
        origEnd: number;
        origResourceId: string;
        origResourceIndex: number;
        grabX: number;
        previewStart: number;
        previewEnd: number;
        previewResourceIndex: number;
        /** The pointer's height, in content space, once the preview follows it. */
        pointerY?: number;
        moved: boolean;
        companions?: ResourceTimelineEditCompanion[];
    }

    /** One bar of a multi-move, with where it was. */
    export interface ResourceTimelineMove {
        alloc: ResourceTimelineAllocation;
        start: number;
        end: number;
        resourceIndex: number;
        prevResourceId: string;
        prevStart: number;
        prevEnd: number;
    }

    /** A view described so it survives a reload (see _captureViewAnchor). */
    export interface ResourceTimelineViewAnchor {
        scrollY: number;
        rowId: string | null;
        rowOffset: number;
        /** The row's height when it was captured, 0 without a row. */
        rowHeight: number;
        leadTime?: number;
    }

    /** The view to apply on the next layout: the first load's centering on now, or a captured view. */
    export interface ResourceTimelinePendingScroll extends Partial<ResourceTimelineViewAnchor> {
        centerOnNow?: boolean;
    }

    /** The visual and behavioural options, keyed like the camelCased .NET options model. */
    export interface ResourceTimelineConfig {
        resourceHeight: number;
        timeAxisHeight: number;
        resourceAxisWidth: number;
        resourceIndent: number;
        dateRowHeight: number;
        barHeight: number;
        barMargin: number;
        stackLabelClearance: boolean;
        stackOnLabelCollision: boolean;
        collapseMatchingEdgeLabels: boolean;
        stickyBarLabels: boolean;
        alwaysShowBarTexts: boolean;
        minBarWidth: number;
        minBarWidthForLabels: number;
        barLabelFont: string;
        barLabelGap: number;
        barIconSize: number;
        dateLabelFont: string;
        hourLabelFont: string;
        resourceLabelFont: string;
        resourceGroupFont: string;
        resourceChevronFont: string;
        resourceChevronGap: number;
        colors: { [key: string]: string };
        dragThreshold: number;
        hitTolerance: number;
        timeZone: string | null;
        locale: string | null;
        firstDayOfWeek: number | string | null;
        hour12: boolean;
        nonWorkingDays: number[];
        workingHoursStart: number | null;
        workingHoursEnd: number | null;
        surface: any;
        axisLines: any;
        groupSeparators: any;
        maxStackLanes: number;
        showUtcTime: boolean;
        pixelsPerHour: number | null;
        minPixelsPerHour: number;
        maxPixelsPerHour: number;
        autoScrollToNow: boolean;
        preserveScrollOnReload: boolean;
        nowLineRefreshMs: number;
        panToDayStart: boolean;
        editable: boolean;
        editSnapMinutes: number;
        snapToTimeZone: boolean;
        editResizeHandlePx: number;
        editMinDurationMinutes: number;
        allowResourceChange: boolean;
        allowOverlap: boolean;
        emptyDragAction: string;
        allowDelete: boolean;
        showTooltips: boolean;
        tooltipDelayMs: number;
        tooltipTemplate: boolean;
        viewReports: boolean;
        windowBufferFactor: number;
        windowRefetchThreshold: number;
        windowDebounceMs: number;
        resourceTemplate: boolean;
        resourceAxisResizable: boolean;
        resourceAxisMinWidth: number;
        resourceAxisMaxWidth: number;
        renderer: string;
        disabled: boolean;
        strings: { [key: string]: string };
    }

    export class ResourceTimelineEngine {
        // ---- Fields ----
        //
        // Declared here and initialized in the constructor, which documents each
        // one where it is set; those marked with ! are set by a method the
        // constructor calls, or lazily on first use.

        public wrapper: HTMLElement;
        public dotNetRef: DotNetObject | null;
        private _rendererRegistry: ResourceTimelineRendererRegistry;
        public config: ResourceTimelineConfig;

        private _configGen: number;
        private _configSnap: Readonly<ResourceTimelineConfig> | null;
        private _configSnapGen: number;

        // Theme layering (see setTheme): the theme in force, and what the options
        // have set explicitly, which a theme never overrides.
        private _theme: ResourceTimelineTheme | null;
        private _explicitColors: { [key: string]: string };
        // The fonts as the options wrote them; config holds them as resolved.
        private _explicitFonts: Map<string, string>;
        /**
         * Resolves a font an option set to one a detached canvas measures as the page draws it, or null to take it as it
         * is (see _resolveFont). Set by the host, ahead of the first theme.
         */
        public fontResolver: ((font: string) => string | null) | null | undefined;

        // Data
        public resources: ResourceTimelineResource[];
        private _rows: ResourceTimelineRow[];
        private _childrenById: Map<string, ResourceTimelineResource[]>;
        private _resourceRoots: ResourceTimelineResource[];
        private _collapsed: Set<string>;
        private _rowIndexById: Map<string, number>;
        public timeRange: { start: number | null; end: number | null };
        public allocations: ResourceTimelineAllocation[];
        public allocationsByResource: Map<string, ResourceTimelineRowIndex>;
        private _laneInfo: WeakMap<ResourceTimelineAllocation, ResourceTimelineLaneInfo>;
        public imageCache: Map<string, HTMLImageElement>;

        // State
        public selectedBars: Set<string>;
        public scrollX: number;
        public scrollY: number;
        public drag: ResourceTimelineMarqueeDrag | null;
        private _marqueeDirty: boolean;
        public edit: ResourceTimelineEditGesture | null;
        // An edit (a keyboard one, a pointer one or a multi-bar move) is waiting
        // for the host's answer (see _keyboardEdit).
        private _editPending: boolean;
        // Advanced by every load that replaces the allocations (setData, the
        // batched beginData / endData, beginWindowed, clearData). A host callback
        // of an edit, a create, a paste or a delete captures it before it awaits
        // the host, and an answer arriving after the data was replaced is dropped:
        // the bars it speaks of are gone, and the same ids may name new ones.
        private _dataGeneration: number;
        private _tooltip: ResourceTimelineTooltip | null;

        // Windowed loading
        private _windowed: boolean;
        private _windowSession: number;
        private _loadedStart: number;
        private _loadedEnd: number;
        private _windowRequestId: number;
        private _windowAppliedId: number;
        private _windowPending: boolean;
        private _pendingStart: number;
        private _pendingEnd: number;
        private _windowCheckTimer: number | null;

        // DOM chrome around the surface
        private _resourceOverlay: HTMLElement | null;
        // The rows last reported to .NET, serialized (see _reportResourceRows).
        private _reportedRowsKey: string | null;
        private _axisSplitter: HTMLElement | null;
        private _axisResize: { pointerId: number; startX: number; startWidth: number } | null;
        private _axisResizeCursorLocked!: boolean;
        private _prevBodyCursor!: string;
        private _prevBodyUserSelect!: string;
        private _liveRegion!: HTMLElement | null;
        private _contentDiv: HTMLElement | null;
        private _spacerW: number;
        private _spacerH: number;
        // Whether data-bit-esc="claim" is on the wrapper (see _syncEscapeClaim).
        private _escClaimed: boolean;

        // Gestures
        private _touch: { x: number; y: number; additive: boolean; range: boolean } | null;
        private _press: { pointerId: number; x: number; y: number } | null;
        private _suppressClick: boolean;
        private _lastClick: { t: number; x: number; y: number; count: number } | null;

        // Keyboard focus
        private _focusResource: number;
        private _focusAlloc: ResourceTimelineAllocation | null;
        private _hasFocus: boolean;

        // Streaming load
        private _loadBuffer: ResourceTimelineAllocation[] | null;
        private _loadExpected: number;

        // Layout caches
        private _barLayoutGen: number;
        private _decorGen: number;
        private _decorBoxes: WeakMap<ResourceTimelineAllocation, ResourceTimelineDecorationBox>;
        private _labelMetricsCache: ResourceTimelineLabelMetrics | null;
        private _labelWidths: Map<string, number> | null;
        private _labelWidthsGen: number;
        private _fittedLabels: Map<string, string | null> | null;
        // A text of each font measured, and its width then (see _fontsChanged).
        private _fontProbes: Map<string, { font: string; text: string; width: number }> | null;
        private _labelScale: number;
        private _hourLabelWidth: { key: string; width: number } | null;
        private _fontsLoading: boolean;
        private _onFontsLoading: () => void;
        private _validFonts: Map<string, number | null | false> | null;
        private _validFontsGen: number;
        private _lineTextBoxes: number[];
        private _spanScratch: ResourceTimelineSpan;
        private _arrangeScratch: ResourceTimelineTextArrangement | null;
        private _anchorScratch: ResourceTimelineTextAnchors | null;
        private _centeredSections: ResourceTimelineCenteredSection[];
        private _edgeLabels: WeakMap<ResourceTimelineAllocation, ResourceTimelineEdgeLabels>;
        private _laneScale: number | null;
        private _rowHeights: number[];
        private _rowTops: number[];
        private _rowGaps: number[];
        private _separator: ResourceTimelineSeparatorSpec | null;

        private _lastView: { start: number; end: number; pph: number } | null;
        private _warnedAllocIds: Set<string>;
        private _resourceIdSet: Set<string>;
        private _selectionAnchorId: string | null;
        private _copyClipboard: string[];
        private _overflowHits: ResourceTimelineOverflowHit[];
        private _lastHoverId: string | null | undefined;
        private _lastNowX: number;

        // Frame and viewport
        public visibleTimeRange: ResourceTimelineTimeRange | null;
        public animationFrame: number | null;
        private _scrollRaf: number | null;
        private _surfaceRect: DOMRect | null;
        private _viewportW: number;
        private _viewportH: number;
        private _visibleWidth: number;
        private _pixelsPerMs: number;
        private _pixelsPerHour: number;
        private _userPixelsPerHour: number | null;
        private _virtualWidth: number;
        private _virtualScrollMaxX: number;
        private _scrollScaleX: number;
        private _firstLoadDone: boolean;
        private _pendingScroll: ResourceTimelinePendingScroll | null;
        private _pendingRowAnchor: ResourceTimelineViewAnchor | null;
        private _streamScroll: ResourceTimelinePendingScroll | null;
        private _measureCtx: CanvasRenderingContext2D;
        private _renderedResolvers: Array<() => void>;
        private _renderPending: boolean;
        private _renderErrors: number | undefined;
        private _time!: ResourceTimelineZonedTime;
        // The widest label of each date-row format measured so far, for one
        // locale and date font (see _dateRowLabelWidth); dropped when a web font
        // finishes loading (_handleFontsLoaded).
        private _dateRowWidths: { key: string; widths: { [format: string]: number } } | null | undefined;
        private _disposed!: boolean;

        // Pooled scene and its nodes (see _resetScene)
        private _scene: any;
        private _barNodes!: any[];
        private _dayNodes!: any[];
        private _tickNodes!: any[];
        private _utcTickNodes!: any[];
        private _rowNodes!: any[];
        private _separatorNodes!: any[];
        private _marqueeNode!: { x: number; y: number; width: number; height: number };
        private _ghostNode!: { x: number; y: number; width: number; height: number; color: string; label: string | null; labelBelow: boolean };
        private _surfaceNodes!: any[];
        private _surfaceUsed!: number;

        // Bound handlers, removed on dispose
        private _onResize: () => void;
        private _onScroll: () => void;
        private _onAnyScroll: () => void;
        private _onFontsLoaded: () => void;
        private _onPointerDown: (e: PointerEvent) => void;
        private _onPointerMove: (e: PointerEvent) => void;
        private _onPointerUp: (e: PointerEvent) => void;
        private _onPointerCancel: (e: PointerEvent) => void;
        private _onPointerLeave: () => void;
        private _onPointerEnter: () => void;
        private _onWheel: (e: WheelEvent) => void;
        private _onContextMenu: (e: MouseEvent) => void;
        // Wheel and touch input over the ResourceTemplate overlay, forwarded to the
        // viewport, and its clicks and right-clicks, reported as the resource
        // axis' own (see _bindOverlayInput).
        private _overlayHost: HTMLElement | null;
        private _overlayTouch: { x: number; y: number } | null;
        private _onOverlayWheel: (e: WheelEvent) => void;
        private _onOverlayTouchStart: (e: TouchEvent) => void;
        private _onOverlayTouchMove: (e: TouchEvent) => void;
        private _onOverlayTouchEnd: () => void;
        private _onOverlayClick: (e: MouseEvent) => void;
        private _onOverlayContextMenu: (e: MouseEvent) => void;
        // Clicks and right-clicks on the TopStartContent corner, which sits over
        // the surface as a sibling of the viewport: delegated from the
        // component's root, since the corner comes and goes with its template
        // (see _forwardCornerClick and _suppressCornerMenu).
        private _cornerRoot: HTMLElement | null;
        private _onCornerClick: (e: MouseEvent) => void;
        private _onCornerContextMenu: (e: MouseEvent) => void;
        private _onKeyDown: (e: KeyboardEvent) => void;
        private _onFocusIn: () => void;
        private _onFocusOut: () => void;
        private _onAxisSplitterPointerDown!: (e: PointerEvent) => void;
        private _onAxisSplitterPointerMove!: (e: PointerEvent) => void;
        private _onAxisSplitterPointerUp!: (e: PointerEvent) => void;
        private _onAxisSplitterPointerCancel!: (e: PointerEvent) => void;
        private _onAxisSplitterKeyDown!: (e: KeyboardEvent) => void;

        public renderer: ResourceTimelineRenderer | null;
        private _nowTimer: number | null;
        private _resizeObserver!: ResizeObserver | null;

        constructor(wrapper: HTMLElement, dotNetRef: DotNetObject | null, options: any, rendererRegistry: ResourceTimelineRendererRegistry) {
            // The wrapper (scroll viewport) element is passed directly from Blazor
            // as an ElementReference; the renderer creates its surface inside it.
            this.wrapper = wrapper;
            this.dotNetRef = dotNetRef || null;
            this._rendererRegistry = rendererRegistry || {};

            // Visual configuration. Defaults below; overridable via the options
            // argument (and later setOptions). Keys match the camelCased property
            // names of the .NET options model.
            this.config = {
                // Minimum resource-row height. Grows per row when overlapping bars
                // stack taller, preserving the same top/bottom padding a single
                // default-height bar has in a minimum-height row.
                resourceHeight: 40,
                timeAxisHeight: 60,
                resourceAxisWidth: 150,
                // Horizontal indent (px) applied per hierarchy depth level to the
                // resource-axis labels, plus room for the group expand/collapse
                // chevron on parent rows.
                resourceIndent: 16,
                dateRowHeight: 22,
                barHeight: 4,
                // Vertical gap (px) between bars that overlap in time on the same
                // row. Overlapping bars are stacked apart around the row's center
                // line instead of drawn on top of each other; this is the distance
                // between them (0 stacks them touching). Rows grow as needed so
                // the stack keeps the same top/bottom padding as a single bar.
                barMargin: 2,
                // Widens the gap between stacked bars by the vertical room each
                // one's labels and icons need, so a stacked bar's text is not drawn
                // over its neighbour (barMargin alone only keeps the bars apart,
                // which for the default 4px bar leaves labels overlapping). Rows
                // grow to fit. The reserved room is deliberately independent of
                // zoom - decorations themselves are dropped below
                // minBarWidthForLabels - so rows do not reflow while zooming.
                stackLabelClearance: true,
                // Stacks bars whose *painted* spans collide, not only those whose
                // times overlap: two bars minutes apart still draw their labels,
                // icons and delay bars into the gap between them, and one lane
                // cannot hold both legibly. What collides depends on the zoom, so
                // lane membership - and with it row height - is recomputed when the
                // scale changes. Bars too narrow for decorations (see
                // minBarWidthForLabels) claim nothing extra, which is what stops a
                // zoomed-out row from stacking every bar in it - unless
                // alwaysShowBarTexts draws their texts, which then need the room.
                stackOnLabelCollision: true,
                // Draws once the text two neighbouring bars repeat at the edge they
                // face each other with - the first one's end label and the next
                // one's start label, the airport between two legs - instead of
                // twice into the gap, and keeps it from stacking the pair. Decided
                // in pixels like a collision, so it follows the zoom (see
                // _resolveSharedEdgeLabels).
                collapseMatchingEdgeLabels: false,
                // Keeps what is centered on a bar (or on a section) - its above and
                // below labels and icons, its center icons, a section's centered
                // text - inside the bars area while the bar is scrolled partly out
                // of it, instead of at the bar's center, which a long bar can have
                // far off screen. Never moves it past the bar's (or the section's)
                // own edges, or the center icons past the icons inside the bar
                // (see _stickyCenter and _buildBarDecorations).
                stickyBarLabels: false,
                // Draws a bar's texts whatever the zoom and the room around them:
                // past minBarWidthForLabels (its icons still follow it) and
                // beside the other texts of their bar (see _arrangeTexts). It
                // never moves a bar, nor a text because of another bar: whether
                // the bars are stacked for their texts is up to
                // stackOnLabelCollision and stackLabelClearance, which count the
                // texts it draws, and with those off texts may overlap.
                alwaysShowBarTexts: false,
                minBarWidth: 2,
                // Decorations are skipped when the main bar's drawn width falls
                // below this threshold, keeping dense timelines readable.
                minBarWidthForLabels: 24,
                // The fonts default to DEFAULT_FONTS, in a theme's font family
                // while no option sets them (see setTheme).
                barLabelFont: DEFAULT_FONTS.barLabelFont,
                barLabelGap: 3,
                barIconSize: 16,
                // Axis typography. These are read by every renderer *and* by the
                // engine when it measures a date-row label to pin it, so they have to
                // live in one place - a renderer drawing at a different size than
                // the engine measured would mis-pin the label.
                dateLabelFont: DEFAULT_FONTS.dateLabelFont,
                hourLabelFont: DEFAULT_FONTS.hourLabelFont,
                resourceLabelFont: DEFAULT_FONTS.resourceLabelFont,
                resourceGroupFont: DEFAULT_FONTS.resourceGroupFont,
                resourceChevronFont: DEFAULT_FONTS.resourceChevronFont,
                // Gap between a group row's chevron and its label, in pixels.
                resourceChevronGap: 14,
                // DEFAULT_COLORS, overlaid by a theme's (setTheme) and then by
                // every color the options set. Merged key by key.
                colors: { ...DEFAULT_COLORS },
                // Minimum pointer movement (px) before a press is treated as a
                // rubber-band drag rather than a click.
                dragThreshold: 4,
                // Extra pixels around a bar's drawn extent that still count as a
                // hit, so very short bars remain comfortably clickable.
                hitTolerance: 3,
                // IANA time zone id (e.g. "UTC", "Europe/Berlin") the axis is drawn
                // in: day/hour boundaries and labels are computed in this zone.
                // null uses the viewer's local zone.
                timeZone: null,
                // BCP 47 locale (e.g. "de-DE") for date-row labels, tooltips and
                // screen-reader announcements. null uses the viewer's locale.
                locale: null,
                // First day of the week: 0=Sunday … 6=Saturday. null = locale
                // weekInfo (else Monday). Week column stripes (surface.columns
                // unit "week", and day stripes with align "repeat") start there.
                firstDayOfWeek: null,
                // Hour-row labels as 12-hour clock (e.g. "3 PM"). Tick positions
                // stay on whole hours. Default is 00–23.
                hour12: false,
                // Weekdays shaded as non-working (0=Sun … 6=Sat). Empty = none.
                nonWorkingDays: [],
                // Working-hours window as minutes from local midnight. null = no
                // off-hour bands. Visual only.
                workingHoursStart: null,
                workingHoursEnd: null,
                // Content-pane coloring (column stripes, row stripes, bands).
                // null draws only contentBg. Replaced as a whole by setOptions,
                // not merged. See _buildSurfaceScene.
                surface: null,
                // Per-line colors for the vertical time grid and the horizontal
                // resource grid. null keeps Colors.Grid on every line. Replaced
                // as a whole, like surface. See _colorAxisLines.
                axisLines: null,
                // Bands between resource groups, across the resource column and
                // the content pane. null (or one with no height and no border)
                // draws none. They take room between the rows, so they are part
                // of the row metrics (see _recomputeRowMetrics, _separatorSpec).
                // Replaced as a whole, like surface.
                groupSeparators: null,
                // Max stacking lanes per cluster. 0 = unlimited. Extra bars are
                // hidden and a +N label is drawn at the cluster's trailing edge.
                maxStackLanes: 0,
                // Adds a second hour row to the time axis, in UTC, above the row
                // drawn in `timeZone` and below the day labels. It is an
                // independent hour row - its own boundaries, ticks and whole-hour
                // labels - so its numbers sit horizontally offset from the zone
                // row's by any minutes in that zone's UTC offset. The band below
                // the date row is split between the two rows, so timeAxisHeight is
                // what gives them room.
                showUtcTime: false,
                // Horizontal scale in pixels per hour. null means auto: fit exactly
                // one day into the viewport width (the original behavior). An
                // explicit value (or runtime zoom) is clamped to the min/max below.
                pixelsPerHour: null,
                minPixelsPerHour: DEFAULT_MIN_PIXELS_PER_HOUR,
                maxPixelsPerHour: DEFAULT_MAX_PIXELS_PER_HOUR,
                // Centers the current time in the view on the first data load, so
                // a timeline meant to open "at now" needs no goToNow() call from
                // the host. Only the first load: every later one leaves the
                // viewport alone (see preserveScrollOnReload).
                autoScrollToNow: false,
                // Keeps a reload showing what it was showing - the time at the
                // left edge of the content area and the row at the top - instead
                // of letting a changed range, scale or row list move the view.
                preserveScrollOnReload: false,
                // How often (ms) the "now" indicator is repainted so it keeps up
                // with the wall clock on an idle timeline. 0 stops the ticking.
                nowLineRefreshMs: 60 * 1000,
                // When true, panByDays lands the leading edge on a local midnight
                // (the start of the day `days` calendar days away in `timeZone`)
                // instead of shifting by exactly 24 hours. DST 23/25-hour days
                // are a single step. Default keeps the 24-hour behaviour. A
                // non-null second argument to panByDays wins over this for that
                // call.
                panToDayStart: false,
                // Editing. When editable, a bar can be dragged to move it in time
                // (and, if allowResourceChange, onto another resource row), or
                // grabbed near an edge to resize its start/end. Moves/resizes snap
                // to editSnapMinutes (0 = continuous) and never shrink below
                // editMinDurationMinutes. editResizeHandlePx is the grab zone at
                // each end of the main bar.
                editable: false,
                editSnapMinutes: 15,
                // When true (default), snap to wall-clock multiples of
                // editSnapMinutes from local midnight in timeZone. false keeps
                // the Unix-epoch grid.
                snapToTimeZone: true,
                editResizeHandlePx: 6,
                editMinDurationMinutes: 5,
                allowResourceChange: true,
                // When false, a move/resize that would overlap another unlocked bar
                // on the same resource is refused (touching ends still allowed).
                allowOverlap: true,
                // Empty-content drag: 'marquee' (default) or 'create' (needs Editable
                // and a host OnAllocationCreating handler). Ctrl/Cmd still marquees.
                emptyDragAction: 'marquee',
                // Delete/Backspace removes selected (or focused) bars after the host
                // confirms. Off by default so a stray keypress cannot drop data.
                allowDelete: false,
                // Hover tooltips. When enabled, hovering a bar (mouse/pen) shows a
                // small popup after tooltipDelayMs. The text is the allocation's
                // `tooltip` field, or a default built from its labels/time range.
                showTooltips: true,
                tooltipDelayMs: 300,
                // When true, hover reports to .NET for a Blazor TooltipTemplate
                // overlay instead of the built-in text tooltip.
                tooltipTemplate: false,
                // When true, each change of the visible range or the scale is
                // reported to .NET, which nobody listens to otherwise.
                viewReports: false,
                // On-demand (windowed) data loading. In windowed mode the host
                // serves only the allocations for the requested time window; the
                // engine fetches a window buffered by windowBufferFactor viewports
                // on each side, and refetches once scrolling/zoom brings the visible
                // range within windowRefetchThreshold viewports of the loaded edge.
                // windowDebounceMs coalesces scroll-driven requests.
                windowBufferFactor: 1,
                windowRefetchThreshold: 0.25,
                windowDebounceMs: 150,
                // When the host supplies an HTML resource-column template, the
                // renderer stops drawing the resource labels/chevrons (an HTML
                // overlay renders them instead) and the engine reports its visible
                // rows to .NET.
                resourceTemplate: false,
                // Drag (or keyboard) the divider at the right edge of the resource
                // column to change its width. Off restores a fixed column.
                resourceAxisResizable: true,
                // Clamp for an interactive (or programmatic) resource-column resize.
                // The viewport still keeps at least 100px of content area, so a
                // configured max wider than that is reduced to fit.
                resourceAxisMinWidth: 80,
                resourceAxisMaxWidth: 0,
                // Which renderer paints the scene: 'canvas' (default), 'svg' or
                // 'html'. Can be switched at runtime via setOptions.
                renderer: 'canvas',
                // View-only: while set, no press, hover or key edits, selects or
                // reports anything - only scrolling, paging and zooming still work,
                // and the resource-column splitter is inert. Takes effect at once
                // when switched (an in-progress gesture is canceled).
                disabled: false,
                // What the engine says to the user (see DEFAULT_STRINGS). Merged key
                // by key, like colors.
                strings: { ...DEFAULT_STRINGS }
            };

            // Bumped on every config change, invalidating the frozen scene config
            // snapshot (see _configSnapshot). Initialized before the first
            // _applyOptions call, which bumps it.
            this._configGen = 0;
            this._configSnap = null;
            this._configSnapGen = -1;

            // Theme layering (see setTheme). What an options object sets explicitly
            // is recorded as it is applied, so a theme set later - or again - never
            // overrides it. No theme until the host sets one.
            this._theme = null;
            this._explicitColors = {};
            this._explicitFonts = new Map();

            // Apply caller overrides before anything derived from config is read,
            // then build the (zone-aware) date/time formatters used by the axis.
            this._applyOptions(options);
            this._rebuildDateFormatters();

            // Data
            this.resources = [];
            // Resource hierarchy, derived from `resources` (parentId links). `_rows`
            // is the flat, ordered list of currently *visible* rows (collapsed groups
            // hide their descendants) and is what every layout/hit-test path indexes
            // into instead of `resources` directly. See _rebuildResourceStructure.
            this._rows = [];
            this._childrenById = new Map();   // resourceId -> child resources
            this._resourceRoots = [];         // top-level resources, in input order
            this._collapsed = new Set();      // ids of collapsed group resources
            this._rowIndexById = new Map();   // resourceId -> index into _rows
            this.timeRange = { start: null, end: null };
            this.allocations = [];
            // Persistent index: resourceId -> row index, where a row index is
            // { items, maxStartEdgeMs, maxSpanMs } - the row's allocations sorted
            // by startTime plus the bounds its scans need. See _indexAllocations,
            // and _firstVisibleAllocationIndex for how the bounds are used.
            this.allocationsByResource = new Map();

            // Stacking lane per allocation, as { cluster, lane }. Held in a side
            // table rather than written onto the allocation objects themselves:
            // those come from the host over interop and are not ours to decorate.
            // Weak, so entries disappear with the allocations they describe.
            this._laneInfo = new WeakMap();

            // Cache of loaded <img> elements keyed by source, used to lay out and
            // draw bar icons. Images load asynchronously; a re-render is triggered
            // once each one is ready. Owned by the engine (not the renderer)
            // because decoration layout needs the natural aspect ratio.
            this.imageCache = new Map();

            // State
            // Ids of the selected bars, in the order they were selected (Set
            // preserves insertion order). Ids rather than allocation objects: only
            // membership is ever needed, and holding objects meant a windowed
            // refetch left stale instances behind.
            this.selectedBars = new Set();
            this.scrollX = 0;
            this.scrollY = 0;

            // Rubber-band (marquee) drag state. Coordinates are stored in content
            // space (independent of scroll) so the rectangle tracks the data while
            // the user scrolls mid-drag. Only mouse and pen pointers start a drag;
            // touch is reserved for native scrolling (see _touch below).
            this.drag = null;
            // Set when the marquee rectangle has changed and the selection it
            // implies has not been recomputed yet; consumed by the paint frame.
            this._marqueeDirty = false;

            // In-progress edit (move/resize) of a single allocation via mouse/pen.
            // null when idle. Holds the original and previewed start/end/resource so
            // the change can be drawn as a ghost and committed (or discarded) on
            // pointer up. See handlePointerDown/Move/Up and _buildGhostScene.
            this.edit = null;
            this._editPending = false;
            this._dataGeneration = 0;

            // Hover tooltip, created on first hover (see _ensureTooltip). Owns its
            // own element, timer and positioning - see ResourceTimelineTooltip.
            this._tooltip = null;

            // On-demand (windowed) loading state. When _windowed, allocations are
            // fetched per time window from .NET rather than supplied all at once.
            // _loadedStart/_loadedEnd bound the currently loaded window; the ids and
            // pending flags drop stale responses and avoid duplicate requests.
            // _windowSession is the token .NET hands each windowed load: every
            // request carries it back, and a window of another session (a fetch of
            // the previous Config still running when a new one was assigned) is
            // dropped on both sides, since the request ids start over per session.
            this._windowed = false;
            this._windowSession = 0;
            this._loadedStart = 0;
            this._loadedEnd = 0;
            this._windowRequestId = 0;
            this._windowAppliedId = -1;
            this._windowPending = false;
            this._pendingStart = 0;
            this._pendingEnd = 0;
            this._windowCheckTimer = null;

            // HTML resource-column overlay inner element (set via
            // enableResourceTemplate); translated to follow vertical scroll.
            this._resourceOverlay = null;
            this._reportedRowsKey = null;

            // DOM handle on the resource-axis divider (created lazily). Pointer
            // capture lives on it so a drag keeps tracking outside the column,
            // including when the HTML resource overlay is covering the surface.
            this._axisSplitter = null;
            this._axisResize = null;

            // Whether the wrapper carries data-bit-esc="claim" - whether an Escape
            // pressed in it would do something (see _syncEscapeClaim). It does not
            // until there is a selection.
            this._escClaimed = false;

            // Pending touch interaction. Touch does not start a marquee (so the
            // wrapper can still be panned); a quick, stationary touch is treated as
            // a tap-to-select on release instead.
            this._touch = null;

            // Click / double-click reporting. _press is the surface point of the
            // current pointerdown (cleared on up/cancel). _suppressClick skips the
            // click event after a marquee, edit or pan. _lastClick times successive
            // still presses so the second raises OnDoubleClick as well as OnClick.
            this._press = null;
            this._suppressClick = false;
            this._lastClick = null;

            // Keyboard focus (accessibility). _focusResource is the index of the
            // resource row the keyboard cursor is on; _focusAlloc is the allocation
            // within it that has the roving focus (or null on an empty row).
            // _hasFocus tracks whether the wrapper actually holds DOM focus so the
            // focus ring is only painted while keyboard interaction is possible.
            this._focusResource = -1;
            this._focusAlloc = null;
            this._hasFocus = false;

            // Accumulator for the streaming (chunked) data load; null when no
            // batched load is in progress. See beginData/appendAllocations/endData.
            this._loadBuffer = null;
            this._loadExpected = 0;

            // Bumped whenever barHeight/barMargin change, invalidating the cached
            // per-cluster stacking offsets (see _stackOffset).
            this._barLayoutGen = 1;

            // Bumped whenever an option the decoration measurements are taken from
            // changes, invalidating the caches below. Per-allocation boxes are held
            // weakly (host objects, not ours to decorate) and are dropped wholesale
            // on re-index, since a host may reuse the same objects with new labels.
            this._decorGen = 1;
            this._decorBoxes = new WeakMap();
            this._labelMetricsCache = null;
            this._labelWidths = null;
            this._labelWidthsGen = 0;
            this._fittedLabels = null;
            this._fontProbes = null;
            this._labelScale = this._currentLabelScale();
            this._hourLabelWidth = null;
            this._fontsLoading = false;
            this._validFonts = null;
            this._validFontsGen = 0;
            // Reused per line of bar texts, so leaving out the ones that would
            // overlap allocates nothing (see _placeLineTexts).
            this._lineTextBoxes = [];
            // Reused by the lane pass so measuring a painted span allocates nothing.
            this._spanScratch = { lead: 0, trail: 0 };
            this._arrangeScratch = null;
            this._anchorScratch = null;
            this._centeredSections = [];
            // The bars collapseMatchingEdgeLabels draws an edge label of
            // differently, decided per row by the lane pass. Held weakly and off
            // the allocations for the same reason as the boxes above.
            this._edgeLabels = new WeakMap();
            // Horizontal scale the current lane assignment was built for. Lanes
            // depend on it once decorations count towards overlap; null means they
            // have not been assigned yet. See _syncLanesToScale.
            this._laneScale = null;

            // Per-visible-row layout for variable-height virtualization.
            // _rowTops[i] is the content-space Y of row i's top; _rowTops[n] is the
            // total height of all rows. Rebuilt by _recomputeRowMetrics whenever
            // lanes, bar layout options, or the visible row list change.
            this._rowHeights = [];
            this._rowTops = [0];
            // _rowGaps[i] is the height of the group separator above row i (0 for
            // none), already counted in _rowTops. See _recomputeRowMetrics.
            this._rowGaps = [];
            // The separators _rowGaps was sized for, painted by
            // _buildGroupSeparatorScene. null for none.
            this._separator = null;

            this._lastView = null;
            this._warnedAllocIds = new Set();
            this._resourceIdSet = new Set();
            this._selectionAnchorId = null;
            this._copyClipboard = [];
            this._overflowHits = [];
            this._lastHoverId = undefined;

            // Last x the "now" indicator was painted at, so the once-a-minute tick
            // can skip repaints that would not move it (see _nowTimer).
            this._lastNowX = NaN;

            // Performance helpers
            this.visibleTimeRange = null;
            this.animationFrame = null;
            this._scrollRaf = null;

            // Cached viewport metrics, maintained by the ResizeObserver so the
            // render path never calls getBoundingClientRect (which can force
            // synchronous layout) inside hot loops.
            //
            // The surface's viewport rect is cached for the same reason: pointer
            // coordinates are mapped through it, and pointermove fires at >120Hz on
            // modern trackpads. It is invalidated whenever anything could have moved
            // the surface (resize, any ancestor scroll, renderer swap) and re-read at
            // the start of each gesture, so a stale rect can never affect a click.
            this._surfaceRect = null;
            this._viewportW = 0;   // wrapper width in CSS pixels
            this._viewportH = 0;   // wrapper height in CSS pixels
            this._visibleWidth = 0; // viewport width minus the resource axis
            this._pixelsPerMs = 0;  // horizontal scale (derived from pixelsPerHour)
            this._pixelsPerHour = 0; // effective horizontal scale after clamping
            // Runtime zoom override (pixels per hour) set via the zoom API; null
            // defers to config.pixelsPerHour, and then to auto (one day per view).
            this._userPixelsPerHour = null;

            // Logical (virtual) horizontal scrolling. The full content can be wider
            // than a DOM element is allowed to be (browsers clamp at ~16.7M px), so
            // the scroll spacer is capped and the native scrollLeft is mapped onto a
            // larger virtual space. scrollX below is always the *virtual* horizontal
            // offset (in content pixels); _scrollScaleX is virtual-per-real, and is
            // 1 whenever the content fits within the cap (the common case).
            // Scroll spacer element and the dimensions last written to it, so
            // _relayout can skip redundant style writes.
            this._contentDiv = null;
            this._spacerW = -1;
            this._spacerH = -1;

            this._virtualWidth = 0;     // full content width in px (uncapped)
            this._virtualScrollMaxX = 0; // max virtual scrollX (virtualWidth - viewport)
            this._scrollScaleX = 1;     // virtual px per real (spacer) px, >= 1

            // Whether any data has been loaded yet. The first load is the special
            // one: autoScrollToNow centers it on the current time, and there is no
            // earlier view for preserveScrollOnReload to put back.
            this._firstLoadDone = false;

            // Where the viewport should end up once the next layout runs - the view
            // captured before a reload, or the initial centering on "now". Applied
            // by _relayout, the first point at which the new scale and scroll
            // extent are known (and which defers it while the wrapper has no size).
            this._pendingScroll = null;
            // The row an options change holds at the top of the view, applied by
            // the same layout (see _reconfigure).
            this._pendingRowAnchor = null;
            // The same, held across a streaming load so endData can restore the
            // view again once the bars have settled the row heights.
            this._streamScroll = null;

            // Hidden 2D context used only for text measurement (the bar labels, the
            // axis labels and the resource names). Rendering-agnostic: available
            // regardless of the active renderer, and never attached to the document.
            this._measureCtx = document.createElement('canvas').getContext('2d')!;

            // Seed the viewport size so data arriving before the first
            // ResizeObserver delivery can still be laid out.
            this._measureViewport();

            // Resolvers waiting for the next completed paint (see whenRendered).
            this._renderedResolvers = [];
            this._renderPending = false;

            // Bound handlers so we can remove them on dispose
            this._onResize = () => {
                // Without a ResizeObserver (see _setupResizeObserver) the viewport is measured here instead.
                if (!this._resizeObserver) this._measureViewport();
                this._surfaceRect = null;
                this._relayout();
            };
            this._onScroll = () => this._handleScroll();
            // Capture phase so scrolling in *any* ancestor is seen (scroll events
            // do not bubble). Only drops the cached rect; no layout is read here.
            this._onAnyScroll = () => { this._surfaceRect = null; };
            this._onFontsLoaded = () => { this._fontsLoading = false; this._handleFontsLoaded(); };
            this._onFontsLoading = () => this._watchFontsLoading();
            this._onPointerDown = (e) => this.handlePointerDown(e);
            this._onPointerMove = (e) => this.handlePointerMove(e);
            this._onPointerUp = (e) => this.handlePointerUp(e);
            this._onPointerCancel = (e) => this.handlePointerCancel(e);
            this._onPointerLeave = () => { this._hideTooltip(); this._setCursor(''); };
            // Entering the surface starts a fresh gesture: re-read the rect once so
            // the whole hover/drag that follows maps through an accurate cache.
            this._onPointerEnter = () => { this._surfaceRect = null; };
            this._onWheel = (e) => this.handleWheel(e);
            this._onContextMenu = (e) => this.handleContextMenu(e);
            this._overlayHost = null;
            this._overlayTouch = null;
            this._onOverlayWheel = (e) => this._forwardOverlayWheel(e);
            this._onOverlayTouchStart = (e) => {
                const t = e.touches.length === 1 ? e.touches[0] : null;
                this._overlayTouch = t ? { x: t.clientX, y: t.clientY } : null;
            };
            this._onOverlayTouchMove = (e) => this._forwardOverlayTouch(e);
            this._onOverlayTouchEnd = () => { this._overlayTouch = null; };
            this._onOverlayClick = (e) => this._forwardOverlayClick(e);
            this._onOverlayContextMenu = (e) => {
                // A fresh rect: nothing over the overlay keeps the cached one current.
                this._surfaceRect = null;
                this.handleContextMenu(e);
            };
            this._cornerRoot = null;
            this._onCornerClick = (e) => this._forwardCornerClick(e);
            this._onCornerContextMenu = (e) => this._suppressCornerMenu(e);
            this._onKeyDown = (e) => this.handleKeyDown(e);
            this._onFocusIn = () => { this._hasFocus = true; this.render(); };
            this._onFocusOut = () => { this._hasFocus = false; this.render(); };

            // The renderer must exist before surface events are bound.
            this.renderer = null;
            this._createRenderer(this.config.renderer);

            // Visually hidden live region: keyboard navigation and selection are
            // announced here so screen-reader users get feedback from the surface
            // (which is otherwise opaque to assistive technology).
            this._createLiveRegion();

            this._setupEventListeners();
            this._syncAxisSplitterChrome();

            this._nowTimer = null;
            this._startNowTimer();
        }

        // Keeps the "now" indicator honest on idle timelines (e.g. a wall display
        // nobody scrolls): re-renders every nowLineRefreshMs while the current time
        // falls within the data range. A full redraw is a few milliseconds, which
        // the skips below keep to the ticks that would actually move the line.
        private _startNowTimer(): void {
            const interval = this.config.nowLineRefreshMs;
            if (!(interval > 0)) return;

            this._nowTimer = setInterval(() => {
                if (!this._hasTimeRange()) return;
                // Nothing is presented while the tab is hidden; the next tick after
                // it becomes visible repaints with the correct time anyway.
                if (typeof document !== 'undefined' && document.hidden) return;
                const now = Date.now();
                if (now < this.timeRange.start! || now > this.timeRange.end!) return;
                // Only repaint when the indicator would actually land on a different
                // pixel. Zoomed out far enough, a whole interval's worth of time is
                // well under one pixel and the frame would be identical.
                const x = Math.round(this.getTimeToX(now));
                if (x === this._lastNowX) return;
                this._lastNowX = x;
                this.render();
            }, interval);
        }

        private _stopNowTimer(): void {
            if (this._nowTimer) {
                clearInterval(this._nowTimer);
                this._nowTimer = null;
            }
        }

        // ---- Renderer management ----

        // Instantiates the renderer registered under the given name (falling back
        // to canvas) and hands it the host callbacks it may need asynchronously.
        private _createRenderer(name: string): void {
            const key = String(name || 'canvas').toLowerCase();
            const Renderer = this._rendererRegistry[key] || this._rendererRegistry.canvas;
            if (!Renderer) {
                throw new Error(`BitResourceTimeline: no renderer registered for '${key}'`);
            }
            const renderer = new Renderer(this.wrapper, {
                // Icon images finish loading after the frame that laid them out.
                requestRender: () => { if (this._hasTimeRange()) this.render(); },
                // Used after a canvas backing-store resize, which clears the bitmap
                // synchronously; painting in the same turn avoids a blank flash.
                paintNow: () => { if (this._hasTimeRange()) this._paintNow(); },
                getImage: (src) => this._getImage(src)
            });

            // Validate the contract up front. Without this, a renderer missing a
            // method fails much later, mid-frame, with an error that points at the
            // engine rather than at the renderer that is actually incomplete.
            for (const method of ['resize', 'render', 'dispose']) {
                if (typeof (renderer as any)[method] !== 'function') {
                    throw new TypeError(
                        `BitResourceTimeline: renderer '${key}' does not implement ${method}().`);
                }
            }
            if (!renderer.surface || typeof renderer.surface.addEventListener !== 'function') {
                throw new TypeError(
                    `BitResourceTimeline: renderer '${key}' did not expose a DOM element as 'surface'.`);
            }

            this.renderer = renderer;
        }

        // Swaps the active renderer at runtime (setOptions with a new renderer
        // name): the old surface and its event bindings are torn down, the new
        // renderer takes over, and the next layout pass repaints the same scene.
        private _swapRenderer(name: string): void {
            this._unbindSurfaceEvents();
            this.renderer!.dispose();
            this._createRenderer(name);
            this._bindSurfaceEvents();
            // The cached rect belonged to the old surface element.
            this._surfaceRect = null;
        }

        private _setCursor(cursor: string): void {
            const surface = this.renderer && this.renderer.surface;
            if (surface && surface.style.cursor !== cursor) surface.style.cursor = cursor;
        }

        // Shallow-merges caller-provided visual options into the config, ignoring
        // null/undefined values (so a partial options object only overrides the
        // keys it sets). Colors and strings are merged one level deeper. Keys are
        // expected to already be camelCased (Blazor's JSON interop does this for
        // .NET models). Every color and default font set here is recorded as
        // explicit, which no theme overrides from then on (see setTheme).
        private _applyOptions(options: any): void {
            // Bump unconditionally: callers treat this as "the config may have
            // changed", and the snapshot is cheap to rebuild once.
            this._configGen++;
            if (!options) return;
            const c = this.config as any;
            for (const key of Object.keys(options)) {
                if (key === 'colors' || key === 'strings') continue;
                const value = options[key];
                if (value === null || value === undefined) continue;
                // Only keys the default config declares are accepted. An unknown key
                // is a typo or a stale option name: silently writing it onto the
                // config would do nothing visible and be near-impossible to spot.
                if (!Object.prototype.hasOwnProperty.call(c, key)) {
                    console.warn(`BitResourceTimeline: ignoring unknown option '${key}'`);
                    continue;
                }
                if (Object.prototype.hasOwnProperty.call(DEFAULT_FONTS, key)) {
                    this._explicitFonts.set(key, value);
                    c[key] = this._resolveFont(value);
                } else {
                    c[key] = value;
                }
            }
            if (options.colors) {
                const explicit = this._explicitColors || (this._explicitColors = {});
                for (const key of Object.keys(options.colors)) {
                    const value = options.colors[key];
                    if (value === null || value === undefined) continue;
                    if (!Object.prototype.hasOwnProperty.call(c.colors, key)) {
                        console.warn(`BitResourceTimeline: ignoring unknown color '${key}'`);
                        continue;
                    }
                    c.colors[key] = value;
                    explicit[key] = value;
                }
                this._resolveHourLabelColors();
            }
            if (options.strings) {
                const strings = c.strings || (c.strings = { ...DEFAULT_STRINGS });
                for (const key of Object.keys(options.strings)) {
                    const value = options.strings[key];
                    if (value === null || value === undefined) continue;
                    if (!Object.prototype.hasOwnProperty.call(strings, key)) {
                        console.warn(`BitResourceTimeline: ignoring unknown string '${key}'`);
                        continue;
                    }
                    strings[key] = value;
                }
            }
        }

        // The theme's layer of the config (see setTheme): the colors become the
        // built-in ones, overlaid by the theme's and then by every color the
        // options have set; each default font no option has set is the built-in
        // one, in the theme's font family when it has one. A font an option set is
        // resolved again, since its variables may read differently now.
        private _applyTheme(): void {
            // Bumped like _applyOptions does: the colors and fonts may change.
            this._configGen++;
            const c = this.config as any;
            const theme = this._theme;
            const colors = c.colors;
            for (const key of Object.keys(DEFAULT_COLORS)) colors[key] = DEFAULT_COLORS[key];
            const themeColors = theme ? theme.colors : null;
            if (themeColors) {
                for (const key of Object.keys(themeColors)) {
                    const value = themeColors[key];
                    // A color the theme does not resolve keeps the default, and one
                    // the timeline does not have is not the theme's to add.
                    if (typeof value !== 'string' || !value) continue;
                    if (!Object.prototype.hasOwnProperty.call(DEFAULT_COLORS, key)) continue;
                    colors[key] = value;
                }
            }
            const explicitColors = this._explicitColors;
            if (explicitColors) {
                for (const key of Object.keys(explicitColors)) colors[key] = explicitColors[key];
            }
            this._resolveHourLabelColors();
            const family = theme && theme.fontFamily ? theme.fontFamily : null;
            for (const key of Object.keys(DEFAULT_FONTS)) {
                const explicit = this._explicitFonts.get(key);
                if (explicit !== undefined) {
                    c[key] = this._resolveFont(explicit);
                    continue;
                }
                const font = DEFAULT_FONTS[key];
                // Every built-in font ends in its family; the weight and size before
                // it stay.
                c[key] = family ? font.slice(0, font.length - DEFAULT_FONT_FAMILY.length) + family : font;
            }
        }

        // A font an option set, as it is measured and drawn. The canvas that measures
        // is not in the page, so it ignores a var() and counts an em, a % or a keyword
        // from a size of its own: such a font is resolved by the host, in the place
        // the timeline has in the page. One plainly in px is taken as it is.
        private _resolveFont(font: string): string {
            if (!this.fontResolver || typeof font !== 'string') return font;
            if (fontPxSize(font) !== null && font.indexOf('(') < 0) return font;
            return this.fontResolver(font) || font;
        }

        /** The fonts the options set, as resolved now: what a host compares to tell whether they read differently. */
        public resolvedFonts(): string {
            const fonts: string[] = [];
            this._explicitFonts.forEach((font, key) => fonts.push(key + ':' + this._resolveFont(font)));
            return fonts.join('|');
        }

        // The colors of the two hour rows (localHourLabel, utcHourLabel) follow the
        // label color unless set apart, layer by layer: an option naming the row's
        // color wins, then an option's label color, then the theme's color for the
        // row (which the stylesheet resolves to the theme's label color unless its
        // own variable sets it apart), then the label color in force. So a label
        // color set through the options still reaches the hour rows a theme leaves
        // alone, as it did before the rows had colors of their own.
        private _resolveHourLabelColors(): void {
            const colors = (this.config as any).colors;
            if (!colors) return;
            const explicit = this._explicitColors || {};
            const themeColors = this._theme ? this._theme.colors : null;
            for (const key of HOUR_LABEL_COLORS) {
                const themed = themeColors ? themeColors[key] : null;
                colors[key] = explicit[key]
                    || (explicit.label ? colors.label : null)
                    || (typeof themed === 'string' && themed ? themed : null)
                    || colors.label;
            }
        }

        // The string of a key of the strings option (DEFAULT_STRINGS) with its {0}, {1}, ...
        // placeholders replaced by the arguments, the way a .NET composite format
        // string is ({{ and }} stand for a literal brace; a null argument is empty).
        // A key the config carries no text for falls back to the built-in one.
        private _text(key: string, ...args: any[]): string {
            const strings = this.config.strings;
            let format: string | undefined = strings ? strings[key] : undefined;
            if (typeof format !== 'string') format = DEFAULT_STRINGS[key];
            if (typeof format !== 'string') return key;
            return format.replace(/\{\{|\}\}|\{(\d+)\}/g, (match: string, index: string | undefined) => {
                if (index === undefined) return match === '{{' ? '{' : '}';
                const i = +index;
                if (i >= args.length) return match;
                const value = args[i];
                return value === null || value === undefined ? '' : String(value);
            });
        }

        // The tooltip presentation the config controls.
        private _tooltipStyle(): ResourceTimelineTooltipStyle {
            const c = this.config;
            return { font: c.barLabelFont, background: c.colors.tooltipBg, color: c.colors.tooltipText };
        }

        private _setupEventListeners(): void {
            window.addEventListener('resize', this._onResize);
            window.addEventListener('scroll', this._onAnyScroll, { passive: true, capture: true });
            const fonts = (document as any).fonts;
            if (fonts && fonts.addEventListener) {
                fonts.addEventListener('loadingdone', this._onFontsLoaded);
                fonts.addEventListener('loading', this._onFontsLoading);
            }
            if (fonts && fonts.status === 'loading') this._watchFontsLoading();
            this.wrapper.addEventListener('scroll', this._onScroll, { passive: true });
            this._bindSurfaceEvents();
            // Keyboard interaction is bound to the focusable wrapper (role
            // "application"), not the surface, which cannot take focus itself.
            this.wrapper.addEventListener('keydown', this._onKeyDown);
            this.wrapper.addEventListener('focus', this._onFocusIn);
            this.wrapper.addEventListener('blur', this._onFocusOut);
            this._cornerRoot = this.wrapper.parentElement;
            if (this._cornerRoot) {
                this._cornerRoot.addEventListener('click', this._onCornerClick);
                this._cornerRoot.addEventListener('contextmenu', this._onCornerContextMenu);
            }
            this._setupResizeObserver();
        }

        // Pointer events unify mouse, pen and touch. A mouse/pen drag captures
        // the pointer on the surface, so move/up keep tracking even when it
        // leaves the surface and the drag completes on release anywhere. Bound to
        // the renderer's surface (and re-bound when the renderer is swapped).
        private _bindSurfaceEvents(): void {
            // Typed by what an HTML and an SVG surface have in common, the events.
            const s: GlobalEventHandlers = this.renderer!.surface;
            s.addEventListener('pointerdown', this._onPointerDown);
            s.addEventListener('pointermove', this._onPointerMove);
            s.addEventListener('pointerup', this._onPointerUp);
            s.addEventListener('pointercancel', this._onPointerCancel);
            s.addEventListener('pointerleave', this._onPointerLeave);
            s.addEventListener('pointerenter', this._onPointerEnter);
            // Ctrl/Cmd + wheel (and trackpad pinch, which browsers report as a
            // ctrl-wheel) zooms around the cursor. Non-passive so it can preventDefault.
            s.addEventListener('wheel', this._onWheel, { passive: false });
            s.addEventListener('contextmenu', this._onContextMenu);
        }

        private _unbindSurfaceEvents(): void {
            const s: GlobalEventHandlers | null = this.renderer && this.renderer.surface;
            if (!s) return;
            s.removeEventListener('pointerdown', this._onPointerDown);
            s.removeEventListener('pointermove', this._onPointerMove);
            s.removeEventListener('pointerup', this._onPointerUp);
            s.removeEventListener('pointercancel', this._onPointerCancel);
            s.removeEventListener('pointerleave', this._onPointerLeave);
            s.removeEventListener('pointerenter', this._onPointerEnter);
            s.removeEventListener('wheel', this._onWheel);
            s.removeEventListener('contextmenu', this._onContextMenu);
        }

        // Creates the visually hidden, polite live region used to announce
        // keyboard focus and selection changes to assistive technology.
        private _createLiveRegion(): void {
            const el = document.createElement('div');
            el.className = 'bit-rtm-lvr';
            el.setAttribute('aria-live', 'polite');
            el.setAttribute('aria-atomic', 'true');
            // Off-screen but still read by screen readers (display:none would not
            // be announced). Kept out of the layout/scroll flow - inline, so it
            // never depends on a stylesheet to stay hidden.
            const s = el.style;
            s.position = 'absolute';
            s.width = '1px';
            s.height = '1px';
            s.margin = '-1px';
            s.padding = '0';
            s.border = '0';
            s.overflow = 'hidden';
            s.clip = 'rect(0 0 0 0)';
            s.clipPath = 'inset(50%)';
            s.whiteSpace = 'nowrap';
            this._liveRegion = el;
            (this.wrapper.parentElement || this.wrapper).appendChild(el);
        }

        // Announces a message to screen-reader users via the live region.
        private _announce(message: string): void {
            if (!this._liveRegion) return;
            // Re-set even if unchanged so repeated actions (e.g. hitting the last
            // bar) are still spoken; a spare space toggles the text node.
            this._liveRegion.textContent = this._liveRegion.textContent === message
                ? message + ' '
                : message;
        }

        // Observes the wrapper for viewport size (CSS pixels). This also covers
        // the initial layout: the observer fires once the wrapper has a size.
        // Renderer-specific surface observation (e.g. device-pixel tracking for
        // crisp HiDPI canvas output) lives inside the renderer itself.
        //
        // A browser without ResizeObserver (an old WebView) gets no observer:
        // the viewport is measured again on every resize of the window instead
        // (see _onResize), which misses only a change of the layout around the
        // timeline that leaves the window as it is.
        private _setupResizeObserver(): void {
            if (typeof ResizeObserver === 'undefined') {
                this._resizeObserver = null;
                return;
            }
            this._resizeObserver = new ResizeObserver((entries) => {
                for (const entry of entries) {
                    const size = entry.contentBoxSize && entry.contentBoxSize[0];
                    this._viewportW = size ? size.inlineSize : entry.contentRect.width;
                    this._viewportH = size ? size.blockSize : entry.contentRect.height;
                }
                this._surfaceRect = null;
                this._relayout();
            });
            this._resizeObserver.observe(this.wrapper);
        }

        // Reads the viewport size off the wrapper's layout box: the seed of the
        // constructor, and the whole sizing where there is no ResizeObserver.
        private _measureViewport(): void {
            const wrapperRect = this.wrapper.getBoundingClientRect();
            this._viewportW = wrapperRect.width;
            this._viewportH = wrapperRect.height;
        }

        private _handleScroll(): void {
            // Map the native (capped) scroll position onto the virtual content
            // space. _scrollScaleX is 1 unless the content exceeds the spacer cap.
            this.scrollX = this.wrapper.scrollLeft * this._scrollScaleX;
            this.scrollY = this.wrapper.scrollTop;

            // The tooltip is anchored to a screen point that no longer matches the
            // bar once the content scrolls, so dismiss it. Cheap and must not wait
            // for a frame, or it visibly lags behind the content.
            this._hideTooltip();

            // In windowed mode, scrolling may bring the visible range near the edge
            // of the loaded window; schedule a (debounced) fetch check.
            this._scheduleWindowCheck();

            // Everything else (the overlay transform, the repaint) is a write that
            // only has to land once per frame, so it is deferred to the rAF below
            // rather than run per scroll event.
            if (this._scrollRaf) {
                cancelAnimationFrame(this._scrollRaf);
            }
            this._scrollRaf = requestAnimationFrame(() => {
                if (this._hasTimeRange()) {
                    // Paint on the scroll frame directly instead of scheduling a
                    // second rAF inside render(), which added up to one frame of
                    // lag during fast scrolling.
                    if (this.animationFrame) {
                        cancelAnimationFrame(this.animationFrame);
                        this.animationFrame = null;
                    }
                    // _paintFrame syncs the resource overlay itself.
                    this._paintFrame();
                } else {
                    // Nothing to paint, but the overlay still has to track scroll.
                    this._syncResourceOverlay();
                }
                this._scrollRaf = null;
            });
        }

        // A time range is all that is required to render; an empty resource list
        // simply produces an empty grid (axes only).
        private _hasTimeRange(): boolean {
            return this.timeRange.start != null && this.timeRange.end != null;
        }

        // Largest width (px) the scroll spacer element is allowed to reach. Browsers
        // clamp element dimensions (~16.7M px in Chrome, ~17.1M in Firefox, more in
        // Safari); staying well under the smallest keeps the element valid. When the
        // full content is wider than this, logical scrolling maps the native
        // scrollbar onto the larger virtual range (see _relayout / _handleScroll)
        // so zoom is no longer bounded by the element-size ceiling.
        public static get MAX_SPACER_PX(): number { return 10000000; }

        // Recomputes the effective horizontal scale (pixels per hour -> per ms) from
        // the current zoom/config and the cached viewport width. The scale is bounded
        // only by the configured min/max pixels-per-hour; the browser element-size
        // limit is handled separately by logical scrolling, not by shrinking here.
        private _updateScale(): void {
            const c = this.config;
            this._visibleWidth = Math.max(this._viewportW - c.resourceAxisWidth, 100);

            // Effective scale: runtime zoom, else configured value, else auto-fit
            // one day to the viewport. Explicit values are clamped to the configured
            // min/max; auto-fit is used as-is.
            let pph = this._userPixelsPerHour ?? c.pixelsPerHour;
            if (pph == null || !(pph > 0)) {
                pph = (this._visibleWidth / 24);
            } else {
                // A bound that is not a positive number keeps its default, and
                // inverted bounds are swapped, so the clamp never yields a scale
                // of zero or less (which the axis and the day pans divide by).
                let min = c.minPixelsPerHour > 0 ? c.minPixelsPerHour : DEFAULT_MIN_PIXELS_PER_HOUR;
                let max = c.maxPixelsPerHour > 0 ? c.maxPixelsPerHour : DEFAULT_MAX_PIXELS_PER_HOUR;
                if (min > max) {
                    const swap = min;
                    min = max;
                    max = swap;
                }
                pph = Math.min(Math.max(pph, min), max);
            }

            this._pixelsPerHour = pph;
            this._pixelsPerMs = pph / (60 * 60 * 1000);
        }

        // Re-lays out the viewport: recomputes the scale, sizes the renderer's
        // surface, maintains the scroll spacer / virtual-scroll mapping, and
        // schedules a repaint. (Formerly resizeCanvas.)
        private _relayout(): void {
            if (!this._hasTimeRange()) {
                this._syncAxisSplitterChrome();
                return;
            }

            const cssW = this._viewportW;
            const cssH = this._viewportH;
            if (cssW === 0 || cssH === 0) {
                // Hidden or not laid out yet; the ResizeObserver calls back once
                // the wrapper gets a size. Resolve pending waiters so hosts
                // awaiting whenRendered() are not left hanging.
                this._flushRenderedResolvers();
                return;
            }

            // A narrower viewport can make the current column wider than the
            // content area allows. Skip while the user is dragging the divider
            // (the drag already clamps against the live viewport).
            if (!this._axisResize) {
                const clamped = this._clampResourceAxisWidth(this.config.resourceAxisWidth);
                if (clamped !== this.config.resourceAxisWidth) {
                    this.config.resourceAxisWidth = clamped;
                    this._configGen++;
                    this._syncAxisOverlays();
                    this._notifyResourceAxisWidth(clamped);
                }
            }

            // Read the scroll position BEFORE any style is written below. Reading
            // it afterwards would force a synchronous reflow, and _relayout runs on
            // every wheel tick of a pinch-zoom. The new position is clamped against
            // the new spacer further down, exactly as the browser would.
            const rawScrollLeft = this.wrapper.scrollLeft;

            this._updateScale();
            // Which bars count as overlapping can depend on the scale just computed,
            // and the row heights read below depend on that.
            this._syncLanesToScale();

            // The surface is sticky-positioned over the viewport; the renderer
            // sizes it (and any backing store) to the viewport dimensions.
            this.renderer!.resize(cssW, cssH);

            const totalHeight = this.config.timeAxisHeight + this._totalRowsHeight();
            const timeSpan = this.timeRange.end! - this.timeRange.start!;

            // Full (virtual) content width, which may exceed the element-size cap at
            // high zoom on long ranges. The spacer is capped; the native scrollbar is
            // then mapped onto the wider virtual range (logical scrolling).
            const virtualWidth = this.config.resourceAxisWidth + (timeSpan * this._pixelsPerMs);
            const spacerWidth = Math.min(virtualWidth, ResourceTimelineEngine.MAX_SPACER_PX);
            this._virtualWidth = virtualWidth;
            this._virtualScrollMaxX = Math.max(0, virtualWidth - cssW);
            const realScrollMax = Math.max(1, spacerWidth - cssW);
            // virtual px per real (spacer) px. Exactly 1 while uncapped.
            this._scrollScaleX = this._virtualScrollMaxX > 0
                ? this._virtualScrollMaxX / realScrollMax
                : 1;

            // A spacer element defines the scrollable area inside the wrapper. The
            // reference is cached; re-querying it on every relayout was pure waste.
            let contentDiv = this._contentDiv;
            if (!contentDiv || !contentDiv.isConnected) {
                contentDiv = document.createElement('div');
                contentDiv.className = 'bit-rtm-spc';
                contentDiv.style.position = 'absolute';
                contentDiv.style.top = '0';
                contentDiv.style.left = '0';
                contentDiv.style.pointerEvents = 'none';
                this.wrapper.appendChild(contentDiv);
                this._contentDiv = contentDiv;
                this._spacerW = -1;
                this._spacerH = -1;
            }
            // Skip the style writes when the spacer already has these dimensions;
            // most relayouts (a plain resize, a repeat zoom at the clamp) change
            // neither, and a no-op style write still dirties layout.
            if (spacerWidth !== this._spacerW) {
                contentDiv.style.width = spacerWidth + 'px';
                this._spacerW = spacerWidth;
            }
            if (totalHeight !== this._spacerH) {
                contentDiv.style.height = totalHeight + 'px';
                this._spacerH = totalHeight;
            }

            // Keep the virtual offset consistent with the (possibly re-scaled)
            // native scroll position after a resize/zoom/layout change, clamping
            // the pre-write reading to what the new spacer actually allows.
            const clampedScrollLeft = Math.max(0, Math.min(rawScrollLeft, Math.max(0, spacerWidth - cssW)));
            this.scrollX = clampedScrollLeft * this._scrollScaleX;

            // A view queued by the last data load is applied here, where the scale
            // and the scroll extent it needs are finally known, and before the
            // frame below paints - so the timeline never shows the old position.
            this._applyPendingRowAnchor();
            this._applyPendingScroll();

            // Paint in this turn. Canvas resize clears the backing store immediately;
            // deferring to rAF would present one blank frame (noticeable when a host
            // reflows on selection empty↔non-empty and the ResizeObserver runs).
            this._paintNow();
            this._syncAxisSplitterChrome();

            // In windowed mode a new visible span - a resize, a new PixelsPerHour,
            // the first layout of a timeline that was hidden while it loaded - can
            // uncover what the loaded window does not hold, as a scroll or a zoom
            // can. The initial window is .NET's to fetch, so this waits for it.
            if (this._windowAppliedId >= 0) this._scheduleWindowCheck();
        }

        // Cancels any pending rAF paint and paints the current scene immediately.
        private _paintNow(): void {
            if (this.animationFrame) {
                cancelAnimationFrame(this.animationFrame);
                this.animationFrame = null;
            }
            this._paintFrame();
        }

        // Sets the horizontal scroll to a virtual offset (in content pixels),
        // mapping it back onto the capped native scrollbar. Keeps this.scrollX and
        // the DOM scrollLeft in sync so an immediate repaint is correct.
        private _setVirtualScrollX(virtualX: number): void {
            const clamped = Math.max(0, Math.min(virtualX, this._virtualScrollMaxX));
            this.scrollX = clamped;
            this.wrapper.scrollLeft = this._scrollScaleX > 0 ? clamped / this._scrollScaleX : 0;
        }

        // Vertical counterpart: clamps against the scrollable height (computed the
        // same way the spacer is, rather than read back from the DOM, so this costs
        // no reflow) and keeps scrollY and the DOM in sync.
        private _setScrollY(y: number): void {
            const maxY = Math.max(
                0, this.config.timeAxisHeight + this._totalRowsHeight() - this._viewportH);
            const clamped = Math.max(0, Math.min(y, maxY));
            this.scrollY = clamped;
            this.wrapper.scrollTop = clamped;
        }

        public getTimeToX(time: number): number {
            if (!this._hasTimeRange() || this._pixelsPerMs === 0) return 0;
            const contentX = (time - this.timeRange.start!) * this._pixelsPerMs;
            return this.config.resourceAxisWidth + contentX - this.scrollX;
        }

        public getXToTime(x: number): number {
            if (!this._hasTimeRange() || this._pixelsPerMs === 0) return this.timeRange.start || 0;
            const contentX = (x - this.config.resourceAxisWidth) + this.scrollX;
            return this.timeRange.start! + contentX / this._pixelsPerMs;
        }

        public getResourceToY(resourceIndex: number): number {
            return this.config.timeAxisHeight + this._rowContentTop(resourceIndex) - this.scrollY;
        }

        // The row under a surface y, or -1 - over a group separator too, which
        // belongs to no row.
        public getYToResource(y: number): number {
            const resourceY = y - this.config.timeAxisHeight + this.scrollY;
            return this._rowAtContentY(resourceY);
        }

        // Content-space Y of the top of visible row `i` (0 at the first row).
        // Index `n` (== row count) is valid and returns the total rows height, so
        // the grid can draw the closing line under the last row.
        private _rowContentTop(resourceIndex: number): number {
            const tops = this._rowTops;
            if (!tops || resourceIndex < 0 || resourceIndex >= tops.length) {
                return resourceIndex * this.config.resourceHeight;
            }
            return tops[resourceIndex];
        }

        // Height of visible row `i`, falling back to the configured minimum.
        private _rowHeight(resourceIndex: number): number {
            const heights = this._rowHeights;
            if (!heights || resourceIndex < 0 || resourceIndex >= heights.length) {
                return this.config.resourceHeight;
            }
            return heights[resourceIndex];
        }

        // Height of the group separator above visible row `i`, 0 for none.
        private _rowGap(resourceIndex: number): number {
            const gaps = this._rowGaps;
            if (!gaps || resourceIndex < 0 || resourceIndex >= gaps.length) return 0;
            return gaps[resourceIndex];
        }

        // Total content height of every visible resource row, and of the group
        // separators between them.
        private _totalRowsHeight(): number {
            const tops = this._rowTops;
            return tops && tops.length ? tops[tops.length - 1] : 0;
        }

        // Binary-searches the cumulative row tops for the row whose slot covers
        // contentY (0 at the top of the first resource row), or -1 when out of
        // range. A row's slot is the group separator above it (see _rowGaps) and
        // then its own band, so the slots tile the content without a hole and a
        // point inside a separator falls to the row below it: the first row that
        // is still on screen once the separator is, which is what the culling, the
        // keyboard's first focus and the scroll anchor want. contentY is above the
        // band of the row returned exactly when it is inside that separator; what
        // a point hits is _rowAtContentY, the row a drop goes to _nearestRowAtContentY.
        private _rowIndexAtContentY(contentY: number): number {
            const tops = this._rowTops;
            const n = this._rows.length;
            if (n === 0 || !tops || tops.length < 2 || contentY < 0 || contentY >= tops[n]) {
                return -1;
            }
            // Slot i is [tops[i] - gap(i), tops[i + 1] - gap(i + 1)); the last row
            // has nothing below it, and _rowGap(n) is 0.
            let lo = 0;
            let hi = n - 1;
            while (lo <= hi) {
                const mid = (lo + hi) >> 1;
                if (contentY < tops[mid] - this._rowGap(mid)) hi = mid - 1;
                else if (contentY >= tops[mid + 1] - this._rowGap(mid + 1)) lo = mid + 1;
                else return mid;
            }
            return -1;
        }

        // The row whose own band covers contentY, or -1 over a group separator
        // (or out of range): what a pointer is over.
        private _rowAtContentY(contentY: number): number {
            const index = this._rowIndexAtContentY(contentY);
            return index >= 0 && contentY >= this._rowContentTop(index) ? index : -1;
        }

        // The row nearest to contentY, or -1 out of range: inside a group
        // separator, the row on the side of its middle that contentY is on. Where
        // a moved, resized or created bar lands while the pointer crosses a
        // separator.
        private _nearestRowAtContentY(contentY: number): number {
            const index = this._rowIndexAtContentY(contentY);
            if (index <= 0) return index;
            return contentY < this._rowContentTop(index) - this._rowGap(index) / 2 ? index - 1 : index;
        }

        // Inclusive-ish visible row window for vertical culling. Returns
        // [start, end) with a small pad so partially-visible rows still paint.
        private _visibleRowWindow(pad: number = 1): { start: number; end: number } {
            const n = this._rows.length;
            if (n === 0) return { start: 0, end: 0 };
            const viewH = Math.max(0, this._viewportH - this.config.timeAxisHeight);
            const viewTop = this.scrollY;
            const viewBottom = viewTop + viewH;

            let start = this._rowIndexAtContentY(viewTop);
            if (start < 0) start = viewTop <= 0 ? 0 : n;
            start = Math.max(0, start - pad);

            let end = this._rowIndexAtContentY(Math.max(0, viewBottom - 1e-6));
            if (end < 0) end = viewBottom <= 0 ? -1 : n - 1;
            end = Math.min(n, end + 1 + pad);
            return { start, end };
        }

        // Pixel height of one cluster's stack, measured from the top of the first
        // lane's bar to the bottom of the last lane's. Lanes that inherit the
        // default height are resolved against the current bar layout options.
        //
        // The label clearance *between* lanes counts towards the height; what the
        // outermost lanes need above and below the stack does not, because a row
        // already pads a single bar by (resourceHeight - barHeight) / 2 on each
        // side, which is what its own labels sit in (see _recomputeRowMetrics).
        private _clusterStackHeight(cluster: ResourceTimelineCluster | null | undefined): number {
            if (!cluster) return 0;
            const c = this.config;
            const heights = cluster.laneHeights;
            const count = heights.length;
            if (count === 0) return 0;
            if (count === 1) return this._laneBarHeight(cluster, 0);
            let total = 0;
            for (let i = 0; i < count; i++) {
                if (i > 0) total += c.barMargin + cluster.laneBelow[i - 1] + cluster.laneAbove[i];
                total += this._laneBarHeight(cluster, i);
            }
            return total;
        }

        // Height of the row a cluster needs: its stack with the padding a row has
        // around a single default bar, which holds one line of texts, or with the room
        // more of them need where that is higher (see ResourceTimelineCluster) - on
        // both sides, as the stack is centered on the row.
        private _clusterRowHeight(cluster: ResourceTimelineCluster | null | undefined): number {
            if (!cluster) return 0;
            const c = this.config;
            const padding = Math.max(0, c.resourceHeight - c.barHeight);
            return this._clusterStackHeight(cluster) + Math.max(padding, 2 * cluster.rowAbove, 2 * cluster.rowBelow);
        }

        // Height of the tallest bar of a lane, the bars that inherit the default
        // height included: a lane mixing them with shorter ones is as high as them.
        private _laneBarHeight(cluster: ResourceTimelineCluster, lane: number): number {
            const height = cluster.laneHeights[lane];
            const barHeight = this.config.barHeight;
            if (!height) return barHeight;
            return cluster.laneDefaults[lane] && height < barHeight ? barHeight : height;
        }

        // Rebuilds per-visible-row heights from stack depth so overlapping bars
        // stay inside their row with the same top/bottom padding a single default
        // bar would have in a minimum-height row:
        //   rowH = max(resourceHeight, stackH + (resourceHeight - barHeight))
        // or with more of it, for the texts that would not fit (see _clusterRowHeight).
        // A group separator above a row (see _separatorBefore) pushes that row's
        // top down by its thickness, so every coordinate taken from _rowTops
        // leaves room for it.
        private _recomputeRowMetrics(): void {
            const c = this.config;
            const n = this._rows.length;
            const heights = new Array(n);
            const tops = new Array(n + 1);
            const gaps = new Array(n);
            tops[0] = 0;
            const spec = this._separatorSpec();
            for (let i = 0; i < n; i++) {
                const row = this.allocationsByResource.get(this._rows[i].resource.id);
                heights[i] = Math.max(c.resourceHeight, row ? this._clusterRowHeight(row.maxCluster) : 0);
                gaps[i] = spec && this._separatorBefore(i, spec.maxDepth) ? spec.total : 0;
                tops[i] += gaps[i];
                tops[i + 1] = tops[i] + heights[i];
            }
            this._rowHeights = heights;
            this._rowTops = tops;
            this._rowGaps = gaps;
            this._separator = spec;
        }

        // config.groupSeparators resolved: the room a separator takes, its colors
        // (null for Colors.AxisBorder) and the strips that paint it - the band
        // between the borders, then the borders, each a solid strip, a dashed or
        // dotted line, or for a double border two solid strips with the space
        // between them left unpainted. null when there is nothing to draw - no
        // spec, no height and no border, or a negative depth - so no row gets a
        // gap. Called with the row metrics, not per frame.
        private _separatorSpec(): ResourceTimelineSeparatorSpec | null {
            const spec = this.config.groupSeparators;
            if (!spec || typeof spec !== 'object') return null;
            const height = Math.max(0, Math.floor(+spec.height || 0));
            const borderWidth = Math.max(0, Math.floor(+spec.borderWidth || 0));
            const total = height + 2 * borderWidth;
            if (!(total > 0)) return null;
            const maxDepth = spec.maxDepth == null ? 0 : Math.floor(+spec.maxDepth);
            if (!(maxDepth >= 0)) return null;
            let style = String(spec.borderStyle || 'solid').toLowerCase();
            if (style !== 'dashed' && style !== 'dotted' && style !== 'double') style = 'solid';
            // A double border is two lines and the gap between them, so it needs
            // three pixels at the least; a thinner one is drawn solid, as CSS does.
            if (style === 'double' && borderWidth < 3) style = 'solid';
            const parts: ResourceTimelineSeparatorPart[] = [];
            const part = (offset: number, partHeight: number, border: boolean, dash: number, dashGap: number) => {
                parts.push({ offset, height: partHeight, border, dash, dashGap });
            };
            if (height > 0) part(borderWidth, height, false, 0, 0);
            if (borderWidth > 0) {
                const bw = borderWidth;
                for (const y of [0, bw + height]) {
                    switch (style) {
                        case 'dashed':
                            part(y, bw, true, Math.max(3, 3 * bw), Math.max(2, 2 * bw));
                            break;
                        case 'dotted':
                            part(y, bw, true, bw, bw);
                            break;
                        case 'double': {
                            // Two lines of a third of the width each, as CSS draws it.
                            const line = Math.max(1, Math.round(bw / 3));
                            part(y, line, true, 0, 0);
                            part(y + bw - line, line, true, 0, 0);
                            break;
                        }
                        default:
                            part(y, bw, true, 0, 0);
                    }
                }
            }
            return {
                total,
                maxDepth,
                background: this._colorString(spec.background),
                borderColor: this._colorString(spec.borderColor),
                inResourceAxis: spec.showInResourceAxis !== false,
                parts
            };
        }

        // Whether a group separator goes above visible row `index`: where a group
        // at depth maxDepth or less begins or ends among its siblings. Never above
        // the first row, nor between a group's row and its first child, nor
        // between two leaves.
        private _separatorBefore(index: number, maxDepth: number): boolean {
            if (index <= 0 || index >= this._rows.length) return false;
            const row = this._rows[index];
            if (row.depth > maxDepth) return false;
            const prev = this._rows[index - 1];
            // The row above is deeper: it ends the expanded group of a sibling of
            // this row, or of one of its ancestors.
            if (prev.depth > row.depth) return true;
            // A sibling: separated when either of the two is a group (one above
            // that is expanded would have its children in between, so that one is
            // collapsed). A shallower row above is this row's parent.
            return prev.depth === row.depth && (prev.hasChildren || row.hasChildren);
        }

        // After barHeight/barMargin/resourceHeight change, the tallest cluster per row
        // may change (mixed explicit heights, texts the padding is too short for). Rescan lane membership once; rare path.
        private _refreshMaxClusterLanes(): void {
            for (const row of this.allocationsByResource.values()) {
                let best = null;
                let bestH = -1;
                const seen = new Set();
                for (let i = 0; i < row.items.length; i++) {
                    const info = this._laneInfo.get(row.items[i]);
                    if (!info || !info.cluster || seen.has(info.cluster)) continue;
                    seen.add(info.cluster);
                    const h = this._clusterRowHeight(info.cluster);
                    if (h > bestH) {
                        bestH = h;
                        best = info.cluster;
                    }
                }
                row.maxCluster = best;
            }
        }

        // Rebuilds every row's lane records. Needed when what a lane records - its
        // membership or the room it reserves - depends on an option that changed,
        // as opposed to only the pixels those records are laid out into.
        // With `keepLanes`, bars stay on the lanes they are on (see
        // _assignStackLanes), which only hold at the scale they were assigned for.
        private _reassignAllLanes(keepLanes = false): void {
            const keep = keepLanes && this._laneScale === this._pixelsPerMs;
            this._laneScale = this._pixelsPerMs;
            for (const row of this.allocationsByResource.values()) {
                this._assignStackLanes(row.items, row, keep);
            }
        }

        // Keeps lane assignment in step with the horizontal scale. Which bars
        // collide depends on it once decorations count towards an overlap, so a
        // zoom - or a resize, which moves the auto-fit scale - can change lane
        // membership and therefore row heights. Called from _relayout before the
        // row heights are read, and a no-op in the common case.
        private _syncLanesToScale(): void {
            if (this._laneScale === this._pixelsPerMs) return;
            if (!this.config.stackOnLabelCollision) {
                // Nothing to redo, but record the scale so switching the option on
                // later is what triggers the reassignment.
                this._laneScale = this._pixelsPerMs;
                // Which edge labels collapseMatchingEdgeLabels merges is decided in
                // pixels by the lane pass, so it is redone even when lanes are
                // stacked by time alone - only for the rows that have a pair to
                // merge at all, which most do not.
                if (!this.config.collapseMatchingEdgeLabels) return;
                let changed = false;
                for (const row of this.allocationsByResource.values()) {
                    if (!row.edgePairs) continue;
                    this._assignStackLanes(row.items, row);
                    changed = true;
                }
                if (!changed) return;
                this._recomputeRowMetrics();
                this._reportResourceRows();
                return;
            }
            this._reassignAllLanes();
            this._recomputeRowMetrics();
            this._reportResourceRows();
        }

        public calculateVisibleTimeRange(): ResourceTimelineTimeRange | null {
            if (!this._hasTimeRange() || this._pixelsPerMs === 0) return null;

            const startTime = this.timeRange.start! + (this.scrollX / this._pixelsPerMs);
            const endTime = startTime + (this._visibleWidth / this._pixelsPerMs);

            const padding = (endTime - startTime) * 0.1;
            return {
                start: Math.max(this.timeRange.start!, startTime - padding),
                end: Math.min(this.timeRange.end!, endTime + padding)
            };
        }

        public render(): void {
            if (!this._hasTimeRange() || this._viewportW === 0 || this._viewportH === 0) {
                // Nothing will be painted; resolve pending whenRendered() waiters
                // so hosts (e.g. a loading overlay) are not left hanging.
                this._flushRenderedResolvers();
                return;
            }

            if (this.animationFrame) {
                cancelAnimationFrame(this.animationFrame);
            }

            this.animationFrame = requestAnimationFrame(() => {
                this._paintFrame();
                this.animationFrame = null;
            });
        }

        // Performs one full frame: builds the scene from the current state and
        // hands it to the renderer. Shared by render() and the scroll handler so
        // scroll-triggered updates don't incur a second rAF.
        private _paintFrame(): void {
            // Keep the HTML resource overlay aligned (covers keyboard/programmatic
            // scroll that sets scrollY without a scroll event).
            this._syncResourceOverlay();
            // Marquee selection is recomputed at most once per frame (see
            // handlePointerMove). Doing it here also keeps the selection tracking
            // the data when the viewport scrolls mid-drag.
            if (this._marqueeDirty && this.drag && this.drag.moved) {
                this._marqueeDirty = false;
                this._applyMarqueeSelection();
            }
            try {
                this.visibleTimeRange = this.calculateVisibleTimeRange();
                if (!this.visibleTimeRange) {
                    return;
                }
                if (this._fontsChanged()) {
                    // Lays out and paints the frame itself.
                    this._handleFontsLoaded();
                    return;
                }
                this.renderer!.render(this.buildScene());
                this._renderErrors = 0;
            } catch (error) {
                // A persistent render failure recurs every frame. Log the first few
                // with detail, then go quiet: at 60fps an unthrottled log buries the
                // console (and the original error) within seconds.
                this._renderErrors = (this._renderErrors || 0) + 1;
                if (this._renderErrors <= MAX_RENDER_ERROR_LOGS) {
                    console.error('BitResourceTimeline render error:', error);
                    if (this._renderErrors === MAX_RENDER_ERROR_LOGS) {
                        console.error('BitResourceTimeline: further render errors will be suppressed.');
                    }
                }
            } finally {
                this._flushRenderedResolvers();
                this._notifyViewIfChanged();
            }
        }

        // Resolves any promises returned by whenRendered() now that a paint has
        // completed.
        private _flushRenderedResolvers(): void {
            this._renderPending = false;
            if (this._renderedResolvers.length === 0) return;
            const resolvers = this._renderedResolvers;
            this._renderedResolvers = [];
            for (const resolve of resolvers) resolve();
        }

        // ---- Scene building ----
        //
        // The scene is a plain display list for one frame, already culled to the
        // viewport, with every coordinate in CSS pixels of viewport space. It is
        // semantic (bars, ticks, rows - not raw rects) so retained-mode renderers
        // (SVG/HTML) can produce meaningful elements, while the canvas renderer
        // paints it immediate-mode. Draw order for renderers:
        //   background -> surface -> non-working -> grid -> bars -> now line ->
        //   sticky axes (column/row tints under the labels) -> marquee -> ghost
        // Bars may extend under the axes; the (opaque) axes are drawn after them,
        // exactly like the original canvas z-order. Bars (with their overflow
        // markers), marquee and ghost must be clipped to the content area: no
        // axis covers the top-start corner.
        // The scene object, its arrays and the bar/day/tick nodes inside it are
        // pooled and refilled in place each frame rather than reallocated. A dense
        // frame builds hundreds of nodes, so at 60fps this was the bulk of the
        // engine's garbage. Safe because a scene describes exactly one frame and is
        // consumed synchronously by the renderer - which the contract already
        // requires, since the next frame overwrites it either way.
        private _resetScene(): any {
            let scene = this._scene;
            if (!scene) {
                scene = this._scene = {
                    config: null,
                    viewport: {
                        width: 0, height: 0, axisWidth: 0, axisHeight: 0,
                        dateRowHeight: 0, utcRowY: null
                    },
                    days: [],
                    hourTicks: [],
                    utcTicks: [],
                    gridH: [],
                    gridV: [],
                    // Horizontal line segments across the resource column, present
                    // only for rows that have their own line color. { y, color }.
                    resourceAxisLines: [],
                    // The strips of the group separators: { y, height, color,
                    // dash, dashGap, axis }, see _buildGroupSeparatorScene.
                    groupSeparators: [],
                    resourceRows: null,
                    bars: [],
                    overflow: [],
                    nonWorking: [],
                    // Content-pane fills, then optional tints for the date/hour row
                    // and the resource column. Each is { x, y, width, height, color }.
                    surface: [],
                    surfaceTimeAxis: [],
                    surfaceResourceAxis: [],
                    nowX: null,
                    marquee: null,
                    ghost: null
                };
                // Node pools, indexed in build order and grown to the busiest frame.
                this._barNodes = [];
                this._dayNodes = [];
                this._tickNodes = [];
                this._utcTickNodes = [];
                this._rowNodes = [];
                this._separatorNodes = [];
                this._marqueeNode = { x: 0, y: 0, width: 0, height: 0 };
                this._ghostNode = { x: 0, y: 0, width: 0, height: 0, color: '', label: null, labelBelow: false };
            }
            scene.days.length = 0;
            scene.hourTicks.length = 0;
            scene.utcTicks.length = 0;
            scene.gridH.length = 0;
            scene.gridV.length = 0;
            if (!scene.resourceAxisLines) scene.resourceAxisLines = [];
            else scene.resourceAxisLines.length = 0;
            if (!scene.groupSeparators) scene.groupSeparators = [];
            else scene.groupSeparators.length = 0;
            if (!this._separatorNodes) this._separatorNodes = [];
            scene.bars.length = 0;
            if (!scene.overflow) scene.overflow = [];
            else scene.overflow.length = 0;
            if (!scene.nonWorking) scene.nonWorking = [];
            else scene.nonWorking.length = 0;
            if (!scene.surface) scene.surface = [];
            else scene.surface.length = 0;
            if (!scene.surfaceTimeAxis) scene.surfaceTimeAxis = [];
            else scene.surfaceTimeAxis.length = 0;
            if (!scene.surfaceResourceAxis) scene.surfaceResourceAxis = [];
            else scene.surfaceResourceAxis.length = 0;
            scene.resourceRows = null;
            scene.nowX = null;
            scene.marquee = null;
            scene.ghost = null;
            return scene;
        }

        // Pooled bar node, with every field reset so it never carries a decoration
        // from whichever bar last used this slot.
        private _barNode(index: number): any {
            let node = this._barNodes[index];
            if (node === undefined) {
                node = this._barNodes[index] = {
                    id: '', x: 0, y: 0, width: 0, height: 0, color: '', selected: false,
                    className: '',
                    edges: null, sections: null, outline: null, focusRing: null, icons: null, labels: null,
                    // Reusable backing storage, attached to the public fields above
                    // only when this bar actually has that decoration.
                    _edges: [], _sections: [], _icons: [], _labels: [],
                    _outline: { x: 0, y: 0, width: 0, height: 0 },
                    _focusRing: { x: 0, y: 0, width: 0, height: 0 }
                };
            }
            node.edges = null;
            node.sections = null;
            node.outline = null;
            node.focusRing = null;
            node.icons = null;
            node.labels = null;
            node.className = '';
            node._edges.length = 0;
            node._sections.length = 0;
            node._icons.length = 0;
            node._labels.length = 0;
            return node;
        }

        public buildScene(): any {
            const c = this.config;
            // Contents:
            //   days       [{ sepX|null, sepColor|null, label|null, labelX, labelY }]
            //   hourTicks  [{ x, ts, label|null, labelX, labelY }]  the axis-zone hour
            //                 row; labelX is the center of the label, which is moved
            //                 off its tick at an edge of the axis
            //   utcTicks   the same, for the optional UTC row (empty when off)
            //   gridH      [{ y, color|null }]  horizontal lines; null color is Colors.Grid
            //   gridV      [{ x, ts, color|null }]  vertical lines
            //   resourceAxisLines  [{ y, color }]  row lines inside the resource column
            //   groupSeparators  [{ y, height, color, dash, dashGap, axis }]  the strips
            //                 of the separators between resource groups, painted
            //                 across the content pane over the grid, and across
            //                 the resource column under its labels where axis is set
            //   resourceRows  [{ midY, leftPad, name, drawnName, shortened, nameWidth,
            //                 rightToLeft, hasChildren, collapsed }]  name is the whole
            //                 of it, drawnName what fits the column; null when the
            //                 HTML template overlay is active
            const scene = this._resetScene();
            // Renderers read colors/fonts/dimensions from here. This is a snapshot,
            // not the live config object: a scene describes one frame, and a
            // renderer that retains or defers one must not observe later option
            // changes through it. Rebuilt only when the config actually changes
            // (see _configSnapshot), so the common frame costs nothing.
            scene.config = this._configSnapshot();
            const viewport = scene.viewport;
            viewport.width = this._viewportW;
            viewport.height = this._viewportH;
            viewport.axisWidth = c.resourceAxisWidth;
            viewport.axisHeight = c.timeAxisHeight;
            viewport.dateRowHeight = c.dateRowHeight;
            // Y of the divider between the UTC row (above) and the zone row
            // (below), splitting the band under the day labels in two. null when
            // the UTC row is off, which is what every renderer branches on.
            viewport.utcRowY = c.showUtcTime
                ? (c.dateRowHeight + c.timeAxisHeight) / 2
                : null;
            // The zoned hour boundaries drive both the axis ticks and the vertical
            // grid lines. They are the most expensive thing in the frame (zone
            // lookups), so they are computed once here and shared.
            const step = this._hourStep();
            const hours = this._time.hourBoundaries(
                this.visibleTimeRange!.start, this.visibleTimeRange!.end, step);
            // The UTC row is a second hour row at the same density. Its boundaries
            // are UTC whole hours: the zone row's own under a whole-hour offset, and
            // shifted from them where the offset has minutes in it.
            const utcHours = c.showUtcTime
                ? ResourceTimelineZonedTime.utcRowBoundaries(hours, this.visibleTimeRange!.start, this.visibleTimeRange!.end, step)
                : null;
            this._buildTimeAxisScene(scene, hours, utcHours);
            this._buildGridScene(scene);
            this._buildGroupSeparatorScene(scene);
            this._buildSurfaceScene(scene);
            this._buildNonWorkingScene(scene);
            this._buildBarsScene(scene);
            this._buildNowScene(scene);
            this._buildResourceAxisScene(scene);
            this._buildMarqueeScene(scene);
            this._buildGhostScene(scene);
            return scene;
        }

        // Frozen copy of the config for the scene to carry. Cached and only rebuilt
        // when the config generation changes, so frames that don't change options
        // (i.e. nearly all of them) reuse the same immutable object.
        private _configSnapshot(): Readonly<ResourceTimelineConfig> {
            if (!this._configSnap || this._configSnapGen !== this._configGen) {
                this._configSnap = Object.freeze({
                    ...this.config,
                    colors: Object.freeze({ ...this.config.colors })
                });
                this._configSnapGen = this._configGen;
            }
            return this._configSnap;
        }

        // Top axis row: one label per period - a day, or a run of days, a week, a
        // month, a quarter or a year as the zoom drops (see _dateRowTier) - pinned
        // to stay visible while the period is on screen (sticky-header style), with
        // a separator at each period's start. Below it, hourly ticks/labels thinned
        // to fit the zoom - one row in the axis zone, or two (UTC above it) when
        // showUtcTime is set.
        private _buildTimeAxisScene(scene: any, hours: ResourceTimelineHourBoundary[], utcHours: ResourceTimelineHourBoundary[] | null): void {
            const c = this.config;
            const startX = c.resourceAxisWidth;
            const visibleEndX = this._viewportW;
            const dateRowHeight = c.dateRowHeight;

            const tier = this._dateRowTier();

            // The period with the widest part in view, titled when none has room.
            let widestTs = 0;
            let widestX = 0;
            let widestWidth = 0;
            let titled = false;

            let dayStart = this._dateRowPeriodStart(this.visibleTimeRange!.start, tier);
            // A stuck period walk (a zone that cannot advance) must not hang the frame.
            for (let guard = 0; dayStart <= this.visibleTimeRange!.end && guard < 10000; guard++) {
                const dayEnd = this._dateRowNextPeriod(dayStart, tier);
                if (!(dayEnd > dayStart)) break;
                const dayStartX = this.getTimeToX(dayStart);
                const dayEndX = this.getTimeToX(dayEnd);

                let day = this._dayNodes[scene.days.length];
                if (day === undefined) day = this._dayNodes[scene.days.length] = {};
                day.sepX = null;
                day.sepTs = null;
                day.sepColor = null;
                day.label = null;
                day.labelX = 0;
                day.labelY = dateRowHeight / 2;

                // Day separator at the start boundary.
                if (dayStartX >= startX && dayStartX <= visibleEndX) {
                    day.sepX = dayStartX;
                    day.sepTs = dayStart;
                }

                // Sticky-header pinning: sit at the left of the period's visible
                // span. The tier keeps every period at least as wide as its label
                // and both paddings, so only a period cut by an edge of the view
                // (or of the time range) can have less room than its title takes -
                // or one of a calendar whose titles outgrow the year sampled. A day
                // then goes by its short date, a title may take up its paddings, and
                // one that still does not fit is left out, rather than cut at the
                // edge or stacked on the title next to it.
                const segLeft = Math.max(dayStartX, startX);
                const segRight = Math.min(dayEndX, visibleEndX);
                if (segRight > segLeft) {
                    const width = segRight - segLeft;
                    let label = DATE_ROW_FORMATS[tier.format](this._time, dayStart);
                    if (tier.format === 'date' && this._labelWidth(label, c.dateLabelFont) > width - 2 * DATE_LABEL_PADDING) {
                        label = DATE_ROW_FORMATS.short(this._time, dayStart);
                    }
                    const slack = width - this._labelWidth(label, c.dateLabelFont);
                    if (slack >= 0) {
                        day.label = label;
                        day.labelX = segLeft + Math.min(DATE_LABEL_PADDING, slack / 2);
                        titled = true;
                    } else if (width > widestWidth) {
                        widestTs = dayStart;
                        widestX = segLeft;
                        widestWidth = width;
                    }
                }

                if (day.sepX != null || day.label != null) scene.days.push(day);
                dayStart = dayEnd;
            }

            // A view so narrow that no period in it has room for its title still says
            // which one it shows: the title of the widest, held inside the view. In a
            // node of its own, since a period without a separator or a title has none.
            if (!titled && widestWidth > 0) {
                const label = this._fitLabel(
                    DATE_ROW_FORMATS[tier.format === 'date' ? 'short' : tier.format](this._time, widestTs),
                    c.dateLabelFont, visibleEndX - startX);
                if (label) {
                    const slack = visibleEndX - startX - this._labelWidth(label, c.dateLabelFont);
                    const edge = Math.min(DATE_LABEL_PADDING, slack / 2);
                    let day = this._dayNodes[scene.days.length];
                    if (day === undefined) day = this._dayNodes[scene.days.length] = {};
                    day.sepX = null;
                    day.sepTs = null;
                    day.sepColor = null;
                    day.label = label;
                    day.labelX = Math.min(Math.max(widestX, startX + edge), startX + slack - edge);
                    day.labelY = dateRowHeight / 2;
                    scene.days.push(day);
                }
            }

            // Hour ticks/labels, from the pre-computed boundaries. The zone row
            // occupies the whole band below the date row, or its lower half when
            // the UTC row is shown above it.
            const utcRowY = scene.viewport.utcRowY;
            const hourRowTop = utcRowY == null ? dateRowHeight : utcRowY;
            this._fillHourTicks(scene.hourTicks, this._tickNodes, hours,
                (hourRowTop + c.timeAxisHeight) / 2);
            if (utcHours) {
                this._fillHourTicks(scene.utcTicks, this._utcTickNodes, utcHours,
                    (dateRowHeight + utcRowY) / 2);
            }
        }

        // Culls one row of hour boundaries to the visible span and fills `out` from
        // the given node pool. Both hour rows - the axis zone's and the optional
        // UTC one - are built through here, so they are identical but for their
        // boundaries and the row they are centered in.
        private _fillHourTicks(out: any[], pool: any[], hours: ResourceTimelineHourBoundary[], labelY: number): void {
            const startX = this.config.resourceAxisWidth;
            const visibleEndX = this._viewportW;

            for (let i = 0; i < hours.length; i++) {
                const at = this.getTimeToX(hours[i].ts);
                if (at < startX - HOUR_TICK_TOLERANCE || at > visibleEndX + HOUR_TICK_TOLERANCE) continue;
                const x = Math.min(Math.max(at, startX), visibleEndX);
                const n = out.length;
                let tick = pool[n];
                if (tick === undefined) tick = pool[n] = {};
                tick.x = x;
                tick.ts = hours[i].ts;
                tick.label = this._time.formatHour(hours[i].hour, this.config.hour12);
                tick.labelX = x;
                tick.labelY = labelY;
                out.push(tick);
            }

            if (out.length === 0) return;
            this._holdHourLabel(out[0], out[1], startX, visibleEndX);
            if (out.length > 1) this._holdHourLabel(out[out.length - 1], out[out.length - 2], startX, visibleEndX);
        }

        // Moves the label of the first or the last tick, which is centered on it,
        // inside the time axis when an edge of it would cut the label. The step leaves
        // room for that (see _hourStep), but not on an axis narrower than the label,
        // or where a DST change brings two ticks closer: a label with no room there -
        // it would run into the one of `next`, the tick beside it - is left out, and
        // the tick stays.
        private _holdHourLabel(tick: any, next: any, startX: number, endX: number): void {
            const font = this.config.hourLabelFont;
            const half = this._labelWidth(tick.label, font) / 2;
            const lo = startX + HOUR_LABEL_PADDING + half;
            const hi = endX - HOUR_LABEL_PADDING - half;
            if (tick.x >= lo && tick.x <= hi) return;

            tick.labelX = Math.min(Math.max(tick.x, lo), hi);
            const overlaps = next !== undefined && next.label !== null
                && Math.abs(next.labelX - tick.labelX) < half + this._labelWidth(next.label, font) / 2 + HOUR_LABEL_GAP;
            if (lo > hi || overlaps) tick.label = null;
        }

        // Chooses how many hours to skip between hour ticks/labels so they stay
        // legible at the current zoom. Returns 0 when even one label per day won't
        // fit (the date row then carries the context). Steps snap to tidy divisors
        // of a day so ticks land on 0,2,3,4,6,8,12 or 24-hour marks. The labels are
        // kept far enough apart for the first and the last to be moved in from the
        // edges of the axis - by half their width and the padding - and still stand
        // clear of the ones beside them (see _holdHourLabel).
        private _hourStep(): number {
            const pph = this._pixelsPerHour;
            if (pph <= 0) return 1;
            if (pph * 24 < HOUR_LABEL_MIN_DAY) return 0;
            const spacing = Math.max(HOUR_LABEL_SPACING,
                1.5 * this._widestHourLabel() + HOUR_LABEL_PADDING + HOUR_LABEL_GAP);
            if (pph * 24 < spacing) return 0;
            const needed = spacing / pph; // desired minimum spacing between labels
            for (const n of [1, 2, 3, 4, 6, 8, 12, 24]) {
                if (n >= needed) return n;
            }
            return 24;
        }

        // The widest label of the hour rows, measured once per locale, clock and font.
        private _widestHourLabel(): number {
            const c = this.config;
            const key = [c.locale || '', c.hour12, c.hourLabelFont, this._decorGen].join('|');
            let widest = this._hourLabelWidth;
            if (!widest || widest.key !== key) {
                let width = 0;
                for (let hour = 0; hour < 24; hour++) {
                    width = Math.max(width, this._labelWidth(this._time.formatHour(hour, c.hour12), c.hourLabelFont));
                }
                widest = this._hourLabelWidth = { key, width };
            }
            return widest.width;
        }

        // The date row's step at the current zoom: the finest tier whose shortest
        // period still holds its widest label with padding on both sides. Below
        // the coarsest tier's fit it stays on that tier, the least crowded there is.
        // A format is measured only once the walk reaches it, so a timeline that
        // never zooms out past days never makes the coarser formatters at all.
        private _dateRowTier(): ResourceTimelineDateRowTier {
            const pph = this._pixelsPerHour;
            for (let i = 0; i < DATE_ROW_TIERS.length; i++) {
                const tier = DATE_ROW_TIERS[i];
                if (tier.minHours * pph >= this._dateRowLabelWidth(tier.format) + 2 * DATE_LABEL_PADDING) return tier;
            }
            return DATE_ROW_TIERS[DATE_ROW_TIERS.length - 1];
        }

        // Not every browser fires loadingdone (WebKit does not), so the fonts are
        // also waited for from the start of a load. Once loadingdone came for it,
        // there is nothing left to do.
        private _watchFontsLoading(): void {
            const fonts = (document as any).fonts;
            if (this._fontsLoading || !fonts || !fonts.ready) return;
            this._fontsLoading = true;
            fonts.ready.then(() => setTimeout(() => {
                if (!this._fontsLoading) return;
                this._fontsLoading = false;
                this._handleFontsLoaded();
            }));
        }

        // Whether the labels measured so far would measure differently now: a font
        // face a script loaded and then added to the page is reported by no event,
        // and neither is a change of the scale they are measured at (see
        // _measureText). Asked on every frame, so it measures one text per font - and
        // one more of its first text beyond Latin, whose glyphs may be in another
        // face.
        private _fontsChanged(): boolean {
            if (this._labelScale !== this._currentLabelScale()) return true;
            const probes = this._fontProbes;
            if (probes === null || this._labelWidthsGen !== this._decorGen) return false;
            for (const probe of Array.from(probes.values())) {
                if (this._measureText(probe.text, probe.font) !== probe.width) return true;
            }
            return false;
        }

        // A web font that finishes loading changes how wide the labels are, and the
        // ones measured so far may have been measured in its fallback: measure them
        // again. The lanes - which bars stack, which edge labels
        // collapseMatchingEdgeLabels merges - may have been decided off those widths,
        // so they are decided again.
        private _handleFontsLoaded(): void {
            this._dateRowWidths = null;
            if (this._disposed) return;
            this._labelScale = this._currentLabelScale();
            this._decorGen++;
            const c = this.config;
            if (this.allocationsByResource.size && (c.stackOnLabelCollision || c.collapseMatchingEdgeLabels)) {
                this._barLayoutGen++;
                this._reassignAllLanes();
                this._recomputeRowMetrics();
                this._reportResourceRows();
            }
            if (this._hasTimeRange()) this._relayout();
            else this.render();
        }

        // The widest label a format writes, measured in the date font. A tier is
        // chosen off it rather than off the labels on screen, so it does not flip
        // back and forth as the view scrolls past a long month name.
        //
        // The day formats are measured over every day of a year, which holds every
        // pair of a weekday and a month name with a two-digit day in any calendar
        // the locale may use (a Persian or a lunar month as much as a Gregorian
        // one) - the widest label is a combination no shorter sample is sure to
        // hit. That is a few hundred measures, made once per locale and date font:
        // the cache outlives a new zoned time (every option or theme change makes
        // one), since the zone does not change which names a year of labels uses.
        private _dateRowLabelWidth(format: string): number {
            const font = this.config.dateLabelFont;
            const key = (this._time.locale || '') + '|' + font;
            let cache = this._dateRowWidths;
            if (!cache || cache.key !== key) cache = this._dateRowWidths = { key, widths: {} };
            const known = cache.widths[format];
            if (known !== undefined) return known;

            const utc = ResourceTimelineZonedTime.utc;
            const samples: number[] = [];
            if (format === 'year') {
                samples.push(utc(1988, 6, 15, 12), utc(2026, 6, 15, 12), utc(2099, 6, 15, 12));
            } else if (format === 'month') {
                // Gregorian months (see ResourceTimelineZonedTime.formatMonth).
                for (let month = 1; month <= 12; month++) samples.push(utc(2026, month, 15, 12));
            } else {
                for (let day = 0; day < 365; day++) samples.push(utc(2026, 1, 1 + day, 12));
            }

            const time = this._time;
            const write = DATE_ROW_FORMATS[format];
            let max = 0;
            for (let i = 0; i < samples.length; i++) {
                max = Math.max(max, this._measureText(write(time, samples[i]), font));
            }
            cache.widths[format] = max;
            return max;
        }

        // The start of the date-row period holding `ts`: its local midnight, the
        // first day of its week (FirstDayOfWeek) or month, or New Year's Day.
        // Runs of several units are aligned to the calendar - day and week runs
        // to their ordinal since the epoch, months to the year (quarters start in
        // January, April, July and October), years to multiples of the run - so a
        // period keeps its start as the view scrolls.
        private _dateRowPeriodStart(ts: number, tier: ResourceTimelineDateRowTier): number {
            const time = this._time;
            const p = time.parts(ts);
            switch (tier.unit) {
                case 'day':
                    return time.addDays(ts, -this._mod(this._dayOrdinal(p), tier.n));
                case 'week': {
                    const intoWeek = (this._weekday(p) - this._weekStartDay() + 7) % 7;
                    return time.addDays(ts, -intoWeek - 7 * this._mod(this._weekOrdinal(p), tier.n));
                }
                case 'month': {
                    const index = p.year * 12 + p.month - 1;
                    const start = index - this._mod(index, tier.n);
                    return time.wallClockToTs(Math.floor(start / 12), this._mod(start, 12) + 1, 1, 0, 0, 0);
                }
                default:
                    return time.wallClockToTs(p.year - this._mod(p.year, tier.n), 1, 1, 0, 0, 0);
            }
        }

        // The start of the date-row period after the one starting at `start`.
        // Always later than `start`, so the walk over the visible range ends.
        private _dateRowNextPeriod(start: number, tier: ResourceTimelineDateRowTier): number {
            const time = this._time;
            let next: number;
            if (tier.unit === 'day') {
                next = tier.n === 1 ? time.nextDay(start) : time.addDays(start, tier.n);
            } else if (tier.unit === 'week') {
                next = time.addDays(start, 7 * tier.n);
            } else {
                const p = time.parts(start);
                if (tier.unit === 'month') {
                    const index = p.year * 12 + p.month - 1 + tier.n;
                    next = time.wallClockToTs(Math.floor(index / 12), this._mod(index, 12) + 1, 1, 0, 0, 0);
                } else {
                    next = time.wallClockToTs(p.year + tier.n, 1, 1, 0, 0, 0);
                }
            }
            return next > start ? next : start + tier.minHours * 3600000;
        }

        private _buildGridScene(scene: any): void {
            const c = this.config;
            const startY = c.timeAxisHeight;
            const visibleEndY = this._viewportH;

            const { start: visibleStart, end: visibleEnd } = this._visibleRowWindow(1);

            // Inclusive upper bound, unlike the bar/resource-axis row loops: a grid
            // line is drawn at each row's *top*, so closing the bottom edge of the
            // last row needs the line one index past it.
            for (let i = visibleStart; i <= visibleEnd; i++) {
                // A group separator stands in for the line between its rows.
                if (this._rowGap(i) > 0) continue;
                const y = this.getResourceToY(i);
                if (y >= startY && y <= visibleEndY) {
                    scene.gridH.push({ y, color: null, rowIndex: i });
                }
            }

            // Vertical lines sit exactly under the hour ticks, which the time axis
            // has already culled to the visible span - reuse them rather than
            // repeating the (expensive) zoned-hour walk.
            for (let i = 0; i < scene.hourTicks.length; i++) {
                const tick = scene.hourTicks[i];
                scene.gridV.push({ x: tick.x, ts: tick.ts, color: null });
            }
            this._colorAxisLines(scene);
        }

        // The separators between resource groups, as strips across the timeline:
        // the parts _separatorSpec resolved, in the room _recomputeRowMetrics left
        // above each separated row, clipped to the content area's height so none
        // reaches into the time axis or the corner.
        private _buildGroupSeparatorScene(scene: any): void {
            const spec = this._separator;
            if (!spec) return;
            const c = this.config;
            const top = c.timeAxisHeight;
            const bottom = this._viewportH;
            const fallback = (c.colors && c.colors.axisBorder) || DEFAULT_COLORS.axisBorder;
            const background = spec.background || fallback;
            const borderColor = spec.borderColor || fallback;
            const parts = spec.parts;
            const nodes = this._separatorNodes;
            const { start, end } = this._visibleRowWindow(1);
            let used = 0;
            for (let i = Math.max(1, start); i < end; i++) {
                const gapHeight = this._rowGap(i);
                if (!(gapHeight > 0)) continue;
                const y = this.getResourceToY(i) - gapHeight;
                if (y >= bottom || y + gapHeight <= top) continue;
                for (let p = 0; p < parts.length; p++) {
                    const part = parts[p];
                    const y0 = Math.max(top, y + part.offset);
                    const y1 = Math.min(bottom, y + part.offset + part.height);
                    if (!(y1 > y0)) continue;
                    let node = nodes[used];
                    if (node === undefined) {
                        node = nodes[used] = { y: 0, height: 0, color: '', dash: 0, dashGap: 0, axis: true };
                    }
                    used++;
                    node.y = y0;
                    node.height = y1 - y0;
                    node.color = part.border ? borderColor : background;
                    node.dash = part.dash;
                    node.dashGap = part.dashGap;
                    node.axis = spec.inResourceAxis;
                    scene.groupSeparators.push(node);
                }
            }
        }

        // Recolors grid lines from config.axisLines. A null color still means
        // Colors.Grid. Day separators pick up the vertical color of that midnight,
        // and rows with their own line color also draw that line in the resource column.
        private _colorAxisLines(scene: any): void {
            const spec = this.config.axisLines;
            if (!spec) return;
            const vertical = spec.vertical;
            const verticalColors = vertical && this._colorList(vertical.colors);
            if (verticalColors) {
                const boundariesOnly = !!spec.boundariesOnly;
                for (let i = 0; i < scene.gridV.length; i++) {
                    const line = scene.gridV[i];
                    if (line.ts == null) continue;
                    if (boundariesOnly && !this._isColumnBoundary(vertical, line.ts)) continue;
                    line.color = this._columnColorAt(vertical, line.ts);
                }
                if (scene.gridV.length === 0) this._addMissingBoundaryLines(scene, vertical);
                for (let i = 0; i < scene.days.length; i++) {
                    const day = scene.days[i];
                    if (day.sepX == null || day.sepTs == null) continue;
                    day.sepColor = this._columnColorAt(vertical, day.sepTs);
                }
            }

            const hasRowLines = (spec.horizontal && this._colorList(spec.horizontal.colors))
                || spec.resourceColors
                || this._anyResourceLineColor();
            if (!hasRowLines) return;
            for (let i = 0; i < scene.gridH.length; i++) {
                const line = scene.gridH[i];
                const color = this._rowLineColor(spec, line.rowIndex);
                if (!color) continue;
                line.color = color;
                scene.resourceAxisLines.push({ y: line.y, color });
            }
        }

        private _anyResourceLineColor(): boolean {
            const rows = this._rows;
            for (let i = 0; i < rows.length; i++) {
                if (this._colorString(rows[i].resource && rows[i].resource.lineColor)) return true;
            }
            return false;
        }

        // Stripe color at an instant. Same calendar rules as surface column stripes.
        private _columnColorAt(spec: any, ts: number): string | null {
            const colors = this._colorList(spec.colors);
            if (!colors) return null;
            const key = this._columnKey(spec, ts);
            const offset = spec.offset | 0;
            return colors[this._mod(key + offset, colors.length)];
        }

        private _columnKey(spec: any, ts: number): number {
            const unitName = String(spec.unit || 'day').toLowerCase();
            const unit = unitName === 'hour' ? 'hour' : unitName === 'week' ? 'week' : 'day';
            const align = String(spec.align || 'continuous').toLowerCase() === 'repeat'
                ? 'repeat' : 'continuous';
            const span = Math.max(1, (spec.span | 0) || 1);
            const p = this._time.parts(ts);
            let ordinal;
            if (unit === 'hour') {
                ordinal = align === 'repeat' ? p.hour : (this._dayOrdinal(p) * 24 + p.hour);
            } else if (unit === 'week') {
                ordinal = this._weekOrdinal(p);
            } else if (align === 'repeat') {
                ordinal = (this._weekday(p) - this._weekStartDay() + 7) % 7;
            } else {
                ordinal = this._dayOrdinal(p);
            }
            return Math.floor(ordinal / span);
        }

        // True when `ts` is the first instant of its stripe (midnight, week start,
        // or the first hour of a span).
        private _isColumnBoundary(spec: any, ts: number): boolean {
            return this._columnKey(spec, ts) !== this._columnKey(spec, ts - 60000);
        }

        // When the hour grid has dropped out (zoomed out past a day of labels),
        // still draw the stripe boundaries so a day or week line has somewhere to sit.
        private _addMissingBoundaryLines(scene: any, spec: any): void {
            if (!this.visibleTimeRange || !this._time) return;
            const unitName = String(spec.unit || 'day').toLowerCase();
            const unit = unitName === 'hour' ? 'hour' : unitName === 'week' ? 'week' : 'day';
            const pph = this._pixelsPerHour;
            if (!(pph > 0)) return;
            const lines = scene.gridV;
            const visEnd = this.visibleTimeRange.end;
            let count = 0;
            if (unit === 'hour') {
                if (pph < 1.25) return;
                const points = this._hourStripePoints();
                for (let i = 0; i < points.length && count < 800; i++) {
                    const ts = points[i].ts;
                    if (!this._isColumnBoundary(spec, ts)) continue;
                    this._pushBoundaryLine(lines, ts, this._columnColorAt(spec, ts));
                    count++;
                }
                return;
            }
            let dayStart = this._time.startOfDay(this.visibleTimeRange.start);
            for (let guard = 0; dayStart <= visEnd && guard < 10000 && count < 800; guard++) {
                const dayEnd = this._time.nextDay(dayStart);
                if (!(dayEnd > dayStart)) break;
                if (this._isColumnBoundary(spec, dayStart)) {
                    this._pushBoundaryLine(lines, dayStart, this._columnColorAt(spec, dayStart));
                    count++;
                }
                dayStart = dayEnd;
            }
            lines.sort((a: { x: number }, b: { x: number }) => a.x - b.x);
        }

        private _pushBoundaryLine(lines: any[], ts: number, color: string | null): void {
            const axisX = this.config.resourceAxisWidth;
            const x = this.getTimeToX(ts);
            if (x < axisX || x > this._viewportW || !color) return;
            for (let i = 0; i < lines.length; i++) {
                if (Math.abs(lines[i].x - x) < 0.75) {
                    lines[i].color = color;
                    lines[i].ts = ts;
                    return;
                }
            }
            lines.push({ x, ts, color });
        }

        private _rowStripeColor(rows: any, index: number): string | null {
            if (!rows) return null;
            const palette = this._colorList(rows.colors);
            if (!palette) return null;
            const span = Math.max(1, (rows.span | 0) || 1);
            const offset = rows.offset | 0;
            return palette[this._mod(Math.floor(index / span) + offset, palette.length)];
        }

        // Line along the top of row `index`. The closing line under the last row
        // has no resource and follows the stripe only.
        private _rowLineColor(spec: any, index: number): string | null {
            if (index >= 0 && index < this._rows.length) {
                const resource = this._rows[index].resource;
                const own = this._colorString(resource && resource.lineColor);
                if (own) return own;
                const map = spec.resourceColors;
                if (map && resource) {
                    const mapped = this._colorString(map[resource.id]);
                    if (mapped) return mapped;
                }
            }
            return this._rowStripeColor(spec.horizontal, index);
        }

        // Vertical indicator at the current time, only when "now" falls within the
        // timeline's data range and the visible viewport.
        private _buildNowScene(scene: any): void {
            const now = Date.now();
            if (now < this.timeRange.start! || now > this.timeRange.end!) return;
            const x = this.getTimeToX(now);
            if (x < this.config.resourceAxisWidth || x > this._viewportW) return;
            scene.nowX = x;
        }

        // Content-pane colors: row fills, column stripes, checker cells and explicit
        // bands, culled to the viewport. A stripe's color comes from the calendar
        // (or the row index), not from the scroll position, so it stays put as the
        // user pans. Renderers paint scene.surface in order, under the non-working
        // wash; scene.surfaceTimeAxis / scene.surfaceResourceAxis are tints the
        // axis painters draw under their labels.
        private _buildSurfaceScene(scene: any): void {
            if (!this._surfaceNodes) this._surfaceNodes = [];
            this._surfaceUsed = 0;
            const s = this.config.surface;
            if (!s || !this.visibleTimeRange || !this._hasTimeRange() || !(this._pixelsPerMs > 0)) return;

            const axisX = this.config.resourceAxisWidth;
            const axisY = this.config.timeAxisHeight;
            const contentW = this._viewportW - axisX;
            const contentH = this._viewportH - axisY;
            if (contentW <= 0 || contentH <= 0) return;

            const columns = this._columnStripes(s.columns);
            const fills = this._rowFills(s);
            const combine = String(s.combine || 'overlay').toLowerCase();
            const checker = combine === 'checker' && columns && this._checkerAffordable(columns);

            if (checker) {
                this._paintChecker(scene, columns, s);
            } else if (combine === 'rowsontop') {
                this._paintColumnBands(scene, columns, axisY, contentH);
                this._paintRowBands(scene, fills, axisX, contentW);
            } else {
                this._paintRowBands(scene, fills, axisX, contentW);
                this._paintColumnBands(scene, columns, axisY, contentH);
            }
            this._paintSurfaceBands(scene, s.bands, axisX, axisY, contentH);
            if (s.shadeTimeAxis && columns) this._paintTimeAxisStripes(scene, columns);
            if (s.shadeResourceAxis) {
                this._paintResourceAxisStripes(scene, checker ? this._explicitFills(s) : fills);
            }
        }

        // Positive modulo, so a negative calendar index still picks a color.
        private _mod(n: number, m: number): number {
            return ((n % m) + m) % m;
        }

        private _colorString(value: any): string | null {
            return typeof value === 'string' && value ? value : null;
        }

        private _colorList(colors: any): string[] | null {
            if (!Array.isArray(colors) || colors.length === 0) return null;
            const out = [];
            for (let i = 0; i < colors.length; i++) {
                const color = this._colorString(colors[i]);
                if (color) out.push(color);
            }
            return out.length ? out : null;
        }

        // Resource.Background, else Surface.ResourceColors. Null when neither is set.
        private _explicitRowColor(surface: any, resource: ResourceTimelineResource | null | undefined): string | null {
            if (!resource) return null;
            const own = this._colorString(resource.background);
            if (own) return own;
            const map = surface && surface.resourceColors;
            if (map) return this._colorString(map[resource.id]);
            return null;
        }

        // One color per visible row: explicit color, else the row stripe. null = none.
        private _rowFills(surface: any): (string | null)[] {
            const n = this._rows.length;
            const fills = new Array(n);
            const rows = surface.rows;
            const palette = this._colorList(rows && rows.colors);
            const span = rows ? Math.max(1, (rows.span | 0) || 1) : 1;
            const offset = rows ? (rows.offset | 0) : 0;
            for (let i = 0; i < n; i++) {
                const explicit = this._explicitRowColor(surface, this._rows[i].resource);
                const striped = !explicit && palette
                    ? palette[this._mod(Math.floor(i / span) + offset, palette.length)]
                    : null;
                fills[i] = explicit || striped || null;
            }
            return fills;
        }

        private _explicitFills(surface: any): (string | null)[] {
            const n = this._rows.length;
            const fills = new Array(n);
            for (let i = 0; i < n; i++) {
                fills[i] = this._explicitRowColor(surface, this._rows[i].resource);
            }
            return fills;
        }

        private _dayOrdinal(parts: ResourceTimelineWallClock): number {
            return Math.floor(ResourceTimelineZonedTime.utc(parts.year, parts.month, parts.day) / 86400000);
        }

        private _weekday(parts: ResourceTimelineWallClock): number {
            return new Date(ResourceTimelineZonedTime.utc(parts.year, parts.month, parts.day)).getUTCDay();
        }

        // Weeks aligned to Options.FirstDayOfWeek, so adjacent weeks differ by 1.
        private _weekOrdinal(parts: ResourceTimelineWallClock): number {
            const day = this._dayOrdinal(parts);
            const delta = (this._weekday(parts) - this._weekStartDay() + 7) % 7;
            return Math.floor((day - delta) / 7);
        }

        // Visible column stripes, or null when the pattern would be subpixel noise
        // or more rects than a frame should carry. `key` is the color-cycle index
        // before the row is added, so a checker can shift it per row.
        private _columnStripes(spec: any): ResourceTimelineColumnStripes | null {
            if (!spec) return null;
            const colors = this._colorList(spec.colors);
            if (!colors) return null;
            const unitName = String(spec.unit || 'day').toLowerCase();
            const unit = unitName === 'hour' ? 'hour' : unitName === 'week' ? 'week' : 'day';
            const align = String(spec.align || 'continuous').toLowerCase() === 'repeat'
                ? 'repeat' : 'continuous';
            const span = Math.max(1, (spec.span | 0) || 1);
            const offset = spec.offset | 0;
            const pph = this._pixelsPerHour;
            if (!(pph > 0)) return null;
            const unitHours = unit === 'hour' ? 1 : unit === 'week' ? 168 : 24;
            // A stripe narrower than this reads as a solid blur, and a frame with
            // more than a few hundred of them costs more than the pattern is worth
            // (a year of hours). The content background shows through instead.
            if (pph * unitHours * span < 1.25) return null;
            if ((this._visibleWidth / pph) / (unitHours * span) > 800) return null;

            const stripes: ResourceTimelineStripe[] = [];
            if (unit === 'hour') this._pushHourStripes(stripes, colors, span, offset, align);
            else this._pushCalendarStripes(stripes, colors, span, offset, align, unit);
            if (!stripes.length) return null;
            return { stripes, unit, colors, span, offset };
        }

        private _pushCalendarStripes(out: ResourceTimelineStripe[], colors: string[], span: number, offset: number, align: string, unit: string): void {
            const visEnd = this.visibleTimeRange!.end;
            let dayStart = this._time.startOfDay(this.visibleTimeRange!.start);
            let current = null;
            // A stuck nextDay (a zone that cannot advance) must not hang the frame.
            for (let guard = 0; dayStart < visEnd && guard < 10000; guard++) {
                const dayEnd = this._time.nextDay(dayStart);
                if (!(dayEnd > dayStart)) break;
                const p = this._time.parts(dayStart);
                let ordinal;
                if (unit === 'week') ordinal = this._weekOrdinal(p);
                else if (align === 'repeat') {
                    ordinal = (this._weekday(p) - this._weekStartDay() + 7) % 7;
                } else ordinal = this._dayOrdinal(p);
                const key = Math.floor(ordinal / span);
                const color = colors[this._mod(key + offset, colors.length)];
                if (current && current.key === key) current.endTs = dayEnd;
                else {
                    if (current) this._emitStripe(out, current.startTs, current.endTs, current.color, current.key);
                    current = { startTs: dayStart, endTs: dayEnd, color, key };
                }
                dayStart = dayEnd;
            }
            if (current) this._emitStripe(out, current.startTs, current.endTs, current.color, current.key);
        }

        private _hourStripePoints(): ResourceTimelineHourBoundary[] {
            const HOUR = 3600000;
            const visStart = this.visibleTimeRange!.start;
            const visEnd = this.visibleTimeRange!.end;
            // One boundary before the window so a partial first hour still has a color.
            const lead = this._time.hourBoundaries(visStart - HOUR, visStart, 1);
            const bounds = this._time.hourBoundaries(visStart, visEnd + 2 * HOUR, 1);
            const points = [];
            if (lead.length) points.push(lead[lead.length - 1]);
            for (let i = 0; i < bounds.length; i++) {
                const b = bounds[i];
                if (!points.length || b.ts !== points[points.length - 1].ts) points.push(b);
            }
            return points;
        }

        private _pushHourStripes(out: ResourceTimelineStripe[], colors: string[], span: number, offset: number, align: string): void {
            const points = this._hourStripePoints();
            let current = null;
            for (let i = 0; i < points.length - 1; i++) {
                const a = points[i];
                const b = points[i + 1];
                if (!(b.ts > a.ts)) continue;
                const p = this._time.parts(a.ts);
                const ordinal = align === 'repeat'
                    ? p.hour
                    : (this._dayOrdinal(p) * 24 + p.hour);
                const key = Math.floor(ordinal / span);
                const color = colors[this._mod(key + offset, colors.length)];
                if (current && current.key === key) current.endTs = b.ts;
                else {
                    if (current) this._emitStripe(out, current.startTs, current.endTs, current.color, current.key);
                    current = { startTs: a.ts, endTs: b.ts, color, key };
                }
            }
            if (current) this._emitStripe(out, current.startTs, current.endTs, current.color, current.key);
        }

        private _emitStripe(out: ResourceTimelineStripe[], startTs: number, endTs: number, color: string, key: number): void {
            if (!color || !(endTs > startTs)) return;
            const axisX = this.config.resourceAxisWidth;
            const x0 = Math.max(axisX, this.getTimeToX(startTs));
            const x1 = Math.min(this._viewportW, this.getTimeToX(endTs));
            if (!(x1 > x0)) return;
            out.push({ x: x0, width: x1 - x0, color, key, ts: startTs });
        }

        // Checker cells are one rect per row per stripe. Below a few pixels, or
        // past a few hundred cells, full-height stripes show the same colors
        // without the per-row shift.
        private _checkerAffordable(columns: ResourceTimelineColumnStripes): boolean {
            const stripes = columns.stripes;
            for (let i = 0; i < stripes.length; i++) {
                if (stripes[i].width < 4) return false;
            }
            const { start, end } = this._visibleRowWindow(1);
            return stripes.length * Math.max(0, end - start) <= 800;
        }

        private _rowBand(index: number): { y: number; height: number } | null {
            const top = this.config.timeAxisHeight;
            const y0 = this.getResourceToY(index);
            const y1 = y0 + this._rowHeight(index);
            const c0 = Math.max(top, y0);
            const c1 = Math.min(this._viewportH, y1);
            if (!(c1 > c0)) return null;
            return { y: c0, height: c1 - c0 };
        }

        private _paintColumnBands(scene: any, columns: ResourceTimelineColumnStripes | null, axisY: number, contentH: number): void {
            if (!columns) return;
            const stripes = columns.stripes;
            for (let i = 0; i < stripes.length; i++) {
                const stripe = stripes[i];
                this._pushSurfaceRect(scene.surface, stripe.x, axisY, stripe.width, contentH, stripe.color);
            }
        }

        private _paintRowBands(scene: any, fills: (string | null)[], axisX: number, contentW: number): void {
            const { start, end } = this._visibleRowWindow(1);
            for (let i = start; i < end; i++) {
                const color = fills[i];
                if (!color) continue;
                const band = this._rowBand(i);
                if (!band) continue;
                this._pushSurfaceRect(scene.surface, axisX, band.y, contentW, band.height, color);
            }
        }

        private _paintChecker(scene: any, columns: ResourceTimelineColumnStripes, surface: any): void {
            const axisX = this.config.resourceAxisWidth;
            const contentW = this._viewportW - axisX;
            const { start, end } = this._visibleRowWindow(1);
            const colors = columns.colors;
            const offset = columns.offset;
            const stripes = columns.stripes;
            for (let i = start; i < end; i++) {
                const band = this._rowBand(i);
                if (!band) continue;
                const explicit = this._explicitRowColor(surface, this._rows[i].resource);
                if (explicit) {
                    this._pushSurfaceRect(scene.surface, axisX, band.y, contentW, band.height, explicit);
                    continue;
                }
                for (let s = 0; s < stripes.length; s++) {
                    const stripe = stripes[s];
                    const color = colors[this._mod(stripe.key + i + offset, colors.length)];
                    this._pushSurfaceRect(scene.surface, stripe.x, band.y, stripe.width, band.height, color);
                }
            }
        }

        private _paintSurfaceBands(scene: any, bands: any, axisX: number, axisY: number, contentH: number): void {
            if (!Array.isArray(bands)) return;
            const visStart = this.visibleTimeRange!.start;
            const visEnd = this.visibleTimeRange!.end;
            for (let i = 0; i < bands.length; i++) {
                const band = bands[i];
                if (!band) continue;
                const color = this._colorString(band.color);
                if (!color) continue;
                const start = +band.start;
                const end = +band.end;
                if (!(end > start)) continue;
                const x0 = Math.max(axisX, this.getTimeToX(Math.max(start, visStart)));
                const x1 = Math.min(this._viewportW, this.getTimeToX(Math.min(end, visEnd)));
                if (!(x1 > x0)) continue;
                if (band.resourceId) {
                    const index = this._rowIndexById && this._rowIndexById.get(band.resourceId);
                    if (index == null) continue;
                    const row = this._rowBand(index);
                    if (!row) continue;
                    this._pushSurfaceRect(scene.surface, x0, row.y, x1 - x0, row.height, color);
                } else {
                    this._pushSurfaceRect(scene.surface, x0, axisY, x1 - x0, contentH, color);
                }
            }
        }

        // Day and week stripes tint the date row while its periods line up with
        // them. Zoomed out to where the date row marks runs of days, weeks or
        // months, stripe edges would fall inside its periods, between its
        // separators; the stripes tint the rows under it instead, as hour stripes
        // do, and still echo the columns of the content pane.
        private _paintTimeAxisStripes(scene: any, columns: ResourceTimelineColumnStripes): void {
            const v = scene.viewport;
            let y;
            let height;
            if (columns.unit !== 'hour' && this._dateRowHoldsStripes(scene, columns)) {
                y = 0;
                height = v.dateRowHeight;
            } else {
                y = v.utcRowY == null ? v.dateRowHeight : v.utcRowY;
                height = v.axisHeight - y;
            }
            if (!(height > 0)) return;
            const stripes = columns.stripes;
            for (let i = 0; i < stripes.length; i++) {
                const stripe = stripes[i];
                this._pushSurfaceRect(scene.surfaceTimeAxis, stripe.x, y, stripe.width, height, stripe.color);
            }
        }

        // True when every stripe edge on screen is a date-row separator (the scene's
        // time axis is built first). Both lists run left to right, so one pass.
        private _dateRowHoldsStripes(scene: any, columns: ResourceTimelineColumnStripes): boolean {
            const days = scene.days;
            const stripes = columns.stripes;
            let j = 0;
            // The first stripe's start is where the walk began, not an edge.
            for (let i = 1; i < stripes.length; i++) {
                const ts = stripes[i].ts;
                while (j < days.length && (days[j].sepTs == null || days[j].sepTs < ts)) j++;
                if (j === days.length || days[j].sepTs !== ts) return false;
            }
            return true;
        }

        private _paintResourceAxisStripes(scene: any, fills: (string | null)[]): void {
            const width = this.config.resourceAxisWidth;
            if (!(width > 0)) return;
            const { start, end } = this._visibleRowWindow(1);
            for (let i = start; i < end; i++) {
                const color = fills[i];
                if (!color) continue;
                const band = this._rowBand(i);
                if (!band) continue;
                this._pushSurfaceRect(scene.surfaceResourceAxis, 0, band.y, width, band.height, color);
            }
        }

        // Not `_surfaceRect`: that name is the cached DOM rect used for hit testing.
        private _pushSurfaceRect(list: any[], x: number, y: number, width: number, height: number, color: string | null | undefined): void {
            if (!color || !(width > 0) || !(height > 0)) return;
            const i = this._surfaceUsed++;
            let node = this._surfaceNodes[i];
            if (node === undefined) {
                node = this._surfaceNodes[i] = { x: 0, y: 0, width: 0, height: 0, color: '' };
            }
            node.x = x;
            node.y = y;
            node.width = width;
            node.height = height;
            node.color = color;
            list.push(node);
        }

        // Weekend columns and off-hour bands, clipped to the content area.
        private _buildNonWorkingScene(scene: any): void {
            const c = this.config;
            const days = Array.isArray(c.nonWorkingDays) ? c.nonWorkingDays : [];
            const hasDays = days.length > 0;
            const startMin = c.workingHoursStart;
            const endMin = c.workingHoursEnd;
            const hasHours = startMin != null && endMin != null && endMin > startMin;
            if (!hasDays && !hasHours) return;
            if (!this._hasTimeRange() || this._pixelsPerMs === 0) return;

            const axisX = c.resourceAxisWidth;
            const axisY = c.timeAxisHeight;
            const contentW = this._viewportW - axisX;
            const contentH = this._viewportH - axisY;
            if (contentW <= 0 || contentH <= 0) return;

            const visStart = this.visibleTimeRange!.start;
            const visEnd = this.visibleTimeRange!.end;
            const daySet = hasDays ? new Set(days.map(d => d | 0)) : null;

            let dayStart = this._time.startOfDay(visStart);
            // A stuck nextDay (a zone that cannot advance) must not hang the frame.
            for (let guard = 0; dayStart < visEnd && guard < 10000; guard++) {
                const dayEnd = this._time.nextDay(dayStart);
                if (!(dayEnd > dayStart)) break;
                const p = this._time.parts(dayStart);
                const weekday = new Date(ResourceTimelineZonedTime.utc(p.year, p.month, p.day)).getUTCDay();
                const left = this.getTimeToX(Math.max(dayStart, visStart));
                const right = this.getTimeToX(Math.min(dayEnd, visEnd));
                const x0 = Math.max(axisX, left);
                const x1 = Math.min(this._viewportW, right);
                if (x1 > x0) {
                    if (daySet && daySet.has(weekday)) {
                        scene.nonWorking.push({
                            x: x0, y: axisY, width: x1 - x0, height: contentH
                        });
                    } else if (hasHours) {
                        const morningEnd = this._time.wallClockToTs(
                            p.year, p.month, p.day,
                            Math.floor(startMin / 60), startMin % 60, 0);
                        const eveningStart = this._time.wallClockToTs(
                            p.year, p.month, p.day,
                            Math.floor(endMin / 60), endMin % 60, 0);
                        const m1 = this.getTimeToX(Math.min(morningEnd, visEnd));
                        if (m1 > x0) {
                            scene.nonWorking.push({
                                x: x0, y: axisY, width: Math.min(x1, m1) - x0, height: contentH
                            });
                        }
                        const e0 = Math.max(x0, this.getTimeToX(Math.max(eveningStart, visStart)));
                        if (x1 > e0) {
                            scene.nonWorking.push({
                                x: e0, y: axisY, width: x1 - e0, height: contentH
                            });
                        }
                    }
                }
                dayStart = dayEnd;
            }
        }

        private _emitOverflowLabels(scene: any, resourceAllocations: ResourceTimelineAllocation[], barCenterY: number, startX: number, visibleEndX: number): void {
            const seen = new Set();
            for (let i = 0; i < resourceAllocations.length; i++) {
                const info = this._laneInfo.get(resourceAllocations[i]);
                if (!info || !info.cluster || seen.has(info.cluster)) continue;
                seen.add(info.cluster);
                const extra = info.cluster.overflow;
                if (!extra || !extra.length) continue;
                // Drawn after the last bar of the cluster, or held in at the end of
                // the view while that is still further on: a zoomed-out row can be
                // one cluster far wider than the view. Never before the cluster
                // itself, where it would cover the bars of another one.
                const w = this._overflowMarkerWidth(extra.length);
                const endX = this.getTimeToX(info.cluster.trailEnd);
                if (endX < startX) continue;
                const x = Math.max(Math.min(endX, visibleEndX - w), startX, this.getTimeToX(info.cluster.leadStart));
                if (x > visibleEndX) continue;
                const h = 14;
                const y = barCenterY - h / 2;
                scene.overflow.push({ x, y, width: w, height: h, text: '+' + extra.length });
                this._overflowHits.push({
                    x, y, width: w, height: h,
                    ids: extra.map(a => a.id),
                    // The cluster's own array, so hovering the same marker across
                    // frames keeps one tooltip subject rather than re-arming it.
                    bars: extra
                });
            }
        }

        // Width of the +N marker of `count` hidden bars: its text, 3px in from
        // either side, as the renderers draw it.
        private _overflowMarkerWidth(count: number): number {
            return Math.max(22, Math.ceil(this._labelWidth('+' + count)) + 6);
        }

        // Resource-axis rows (labels/chevrons). Omitted entirely (null) when the
        // HTML resource-column template overlay renders them instead; the renderer
        // then only paints the axis background/border.
        private _buildResourceAxisScene(scene: any): void {
            const c = this.config;
            if (c.resourceTemplate) return;

            const startY = c.timeAxisHeight;
            const visibleEndY = this._viewportH;
            const indent = c.resourceIndent;
            const { start: visibleStart, end: visibleEnd } = this._visibleRowWindow(1);

            const rows = this._rowNodes;
            let count = 0;
            for (let i = visibleStart; i < visibleEnd; i++) {
                const y = this.getResourceToY(i);
                const bottom = y + this._rowHeight(i);
                if (bottom <= startY || y > visibleEndY) continue;
                const row = this._rows[i];
                let node = rows[count];
                if (node === undefined) node = rows[count] = {};
                // At the middle of the row, held within the part of it in view as
                // far as the row allows, so a row higher than the view keeps its name.
                const half = Math.min(ROW_NAME_HEIGHT, bottom - y) / 2;
                node.midY = Math.min(Math.max(Math.min((y + bottom) / 2, visibleEndY - half), y + half, startY + half), bottom - half);
                // Depth reserves room on the left; group rows get a chevron there.
                node.leftPad = 8 + row.depth * indent;
                node.hasChildren = row.hasChildren;
                node.name = row.resource.name || '';
                // Whole up to the border of the column, or else shortened to end a
                // little before it - down to the ellipsis alone where a deep indent
                // leaves no room for a letter.
                const nameX = node.leftPad + (row.hasChildren ? c.resourceChevronGap : 0);
                const font = row.hasChildren ? c.resourceGroupFont : c.resourceLabelFont;
                const room = c.resourceAxisWidth - RESOURCE_AXIS_BORDER - nameX;
                const cutRoom = c.resourceAxisWidth - RESOURCE_NAME_PADDING - nameX;
                node.drawnName = this._fitLabel(node.name, font, room, cutRoom) ?? '…';
                node.shortened = node.drawnName !== node.name && node.drawnName.indexOf('…') >= 0;
                node.nameWidth = Math.max(0, node.shortened ? cutRoom : room);
                node.rightToLeft = node.shortened && RTL_START.test(node.name);
                node.collapsed = row.hasChildren && this._collapsed.has(row.resource.id);
                count++;
            }
            rows.length = count;
            scene.resourceRows = rows;
        }

        private _buildBarsScene(scene: any): void {
            const c = this.config;
            this._overflowHits = [];
            const startX = c.resourceAxisWidth;
            const startY = c.timeAxisHeight;
            const visibleEndX = this._viewportW;
            const visibleEndY = this._viewportH;
            const visStart = this.visibleTimeRange!.start;
            const visEnd = this.visibleTimeRange!.end;

            // Only iterate resources whose row is on screen (vertical culling).
            // Variable row heights use cumulative Y + binary search, not index*h.
            const { start: firstResource, end: lastResource } = this._visibleRowWindow(1);

            for (let resourceIndex = firstResource; resourceIndex < lastResource; resourceIndex++) {
                const resource = this._rows[resourceIndex].resource;
                const resourceY = this.getResourceToY(resourceIndex);
                const rowH = this._rowHeight(resourceIndex);
                if (resourceY + rowH < startY || resourceY > visibleEndY) continue;

                const barCenterY = resourceY + rowH / 2;
                const row = this.allocationsByResource.get(resource.id);
                if (!row) continue;
                const resourceAllocations = row.items;
                const firstBar = scene.bars.length;

                // Binary-search the first allocation that can intersect the visible
                // window instead of linearly skipping everything before it. Any
                // candidate has startTime >= visStart - the row's widest span, so
                // the scan starts there and breaks once startTime passes the window.
                // The texts and icons of a bar reach past it, so one just out of view
                // is still drawn while they are in view.
                const reachMs = this._pixelsPerMs > 0 ? this._rowTextReach(row) / this._pixelsPerMs : 0;
                const firstIndex = this._firstVisibleAllocationIndex(row, visStart - reachMs);
                // The last bar of the row whose labels were laid out this frame.
                let decorated: ResourceTimelineAllocation | null = null;
                for (let i = firstIndex; i < resourceAllocations.length; i++) {
                    const alloc = resourceAllocations[i];
                    // A bar hidden behind a +N marker is drawn while it has the
                    // keyboard focus, on the row's center line and without its texts.
                    const overflowed = this._isOverflow(alloc);
                    if (overflowed && !this._isFocusedBar(alloc)) continue;
                    // The label the bar before shares with this one, when that bar
                    // drew nothing this frame - culled, scrolled out of view while
                    // the gap between them is not. This bar draws it instead, and
                    // is kept (off screen, where it is clipped) while the label
                    // itself is in view, even when the whole gap fills the view.
                    let carried: ResourceTimelineAllocation | null = null;
                    let carriedState: ResourceTimelineEdgeLabels = NO_EDGE;
                    if (i > 0 && decorated !== resourceAllocations[i - 1]) {
                        const before = resourceAllocations[i - 1];
                        const shared = this._edgeLabelState(before);
                        if (shared.shareEnd) {
                            carried = before;
                            carriedState = shared;
                        }
                    }
                    const carriesInView = carried !== null && this._sharedEndLabelInView(carried, carriedState, startX, visibleEndX);
                    // Time-range culling on the effective span (edge bars
                    // included), so delay bars don't pop in/out at the viewport
                    // edges. The list is sorted by startTime, so iteration can
                    // stop once even the longest possible start edge could no
                    // longer reach back into view.
                    if (alloc.startTime - row.maxStartEdgeMs - reachMs > visEnd && !carriesInView) break;
                    if (this._effectiveEndTime(alloc) + reachMs < visStart) continue;
                    if (this._effectiveStartTime(alloc) - reachMs > visEnd && !carriesInView) continue;

                    // Per-bar height (falls back to the configured default),
                    // centered on the row's center line - offset when the bar is
                    // part of an overlapping cluster, so stacked bars are drawn
                    // barMargin apart instead of on top of each other.
                    const barHeight = alloc.height && alloc.height > 0 ? alloc.height : c.barHeight;
                    const stackCenterY = barCenterY + this._stackOffset(alloc);
                    const barTop = stackCenterY - barHeight / 2;

                    const barX = this.getTimeToX(alloc.startTime);
                    const barEndX = this.getTimeToX(alloc.endTime);

                    // Edge (delay) bars extend the drawn span before/after the main
                    // bar, so account for them when culling and when drawing.
                    const startEdgeMs = alloc.startBar && alloc.startBar.duration > 0 ? alloc.startBar.duration : 0;
                    const endEdgeMs = alloc.endBar && alloc.endBar.duration > 0 ? alloc.endBar.duration : 0;
                    const drawStartX = startEdgeMs ? this.getTimeToX(alloc.startTime - startEdgeMs) : barX;
                    const drawEndX = endEdgeMs ? this.getTimeToX(alloc.endTime + endEdgeMs) : barEndX;

                    // Per-bar labels and icons (only when present, to keep the
                    // common path cheap). Level-of-detail: skip decorations for
                    // bars too narrow to sit beside without overlapping their
                    // neighbours, which also avoids a flood of unreadable,
                    // overlapping text on dense timelines. The width test is the
                    // one the lane pass makes, not one on the pixels above, so the
                    // two never disagree at the threshold. alwaysShowBarTexts
                    // draws the texts of a narrower bar all the same, without its
                    // icons.
                    const hasTexts = hasBarTexts(alloc);
                    const carries = (hasTexts || !!alloc.icons?.length) && this._carriesLabels(alloc, this._pixelsPerMs);
                    const decorates = !overflowed && (carries || (hasTexts && c.alwaysShowBarTexts));
                    const reach = decorates && (drawEndX < startX || drawStartX > visibleEndX) ? this._textReach(alloc) : 0;
                    if (drawEndX + reach < startX || (drawStartX - reach > visibleEndX && !carriesInView)) continue;

                    const barWidth = Math.max(c.minBarWidth, barEndX - barX);
                    const isSelected = this.selectedBars.has(alloc.id);

                    const node = this._barNode(scene.bars.length);
                    node.id = alloc.id;
                    node.x = barX;
                    node.y = barTop;
                    node.width = barWidth;
                    node.height = barHeight;
                    node.color = alloc.color || (isSelected ? c.colors.barSelected : c.colors.bar);
                    node.selected = isSelected;
                    node.className = alloc.className || '';

                    // Start edge bar: drawn immediately before the main bar's start.
                    if (startEdgeMs) {
                        node.edges = node._edges;
                        node._edges.push({
                            x: drawStartX, y: barTop,
                            width: Math.max(c.minBarWidth, barX - drawStartX), height: barHeight,
                            color: alloc.startBar!.color || c.colors.bar
                        });
                    }
                    // End edge bar: drawn immediately after the main bar's end.
                    if (endEdgeMs) {
                        node.edges = node._edges;
                        node._edges.push({
                            x: barEndX, y: barTop,
                            width: Math.max(c.minBarWidth, drawEndX - barEndX), height: barHeight,
                            color: alloc.endBar!.color || c.colors.bar
                        });
                    }

                    // The selection outline wraps the full span, edge bars included.
                    if (isSelected) {
                        const outline = node._outline;
                        outline.x = drawStartX - 1;
                        outline.y = barTop - 1;
                        outline.width = Math.max(barWidth, drawEndX - drawStartX) + 2;
                        outline.height = barHeight + 2;
                        node.outline = outline;
                    }

                    // Keyboard focus ring (dashed, distinct from the solid
                    // selection outline), only while the component holds focus so
                    // it never lingers after the user clicks away.
                    if (this._isFocusedBar(alloc)) {
                        const ring = node._focusRing;
                        ring.x = drawStartX - 2;
                        ring.y = barTop - 2;
                        ring.width = Math.max(barWidth, drawEndX - drawStartX) + 4;
                        ring.height = barHeight + 4;
                        node.focusRing = ring;
                    }

                    // Sections paint over the main bar at any zoom; their text and
                    // icons are dropped individually when they stop fitting.
                    if (alloc.sections && alloc.sections.length) {
                        this._buildBarSections(alloc, node, barX, barWidth, barTop, stackCenterY, barHeight);
                    }

                    // The label the bar before shares with this one, when that bar
                    // did not draw it (see `carried`). The stacker keeps a merged
                    // pair on one lane, so this bar's center line is that bar's too.
                    if (carried !== null) {
                        node.labels = node._labels;
                        node._labels.push(this._sharedEndLabel(carried, carriedState, stackCenterY));
                    }

                    if (decorates) {
                        // Past the bar as drawn, which minBarWidth may have widened.
                        const spanEndX = Math.max(drawEndX, barX + barWidth);
                        this._buildBarDecorations(alloc, node, barX, barEndX, drawStartX, spanEndX, barTop, stackCenterY, barHeight, c, carries);
                        // Out of view, and so is all that is drawn around it.
                        if (reach > 0 && !carriesInView && !this._decorationsInView(node, startX, visibleEndX)) continue;
                        decorated = alloc;
                    }

                    scene.bars.push(node);
                }

                this._emitOverflowLabels(scene, resourceAllocations, barCenterY, startX, visibleEndX);
            }
        }

        // Whether a bar is the one that shows the keyboard focus ring.
        private _isFocusedBar(alloc: ResourceTimelineAllocation): boolean {
            return !!this._hasFocus && !!this._focusAlloc && this._focusAlloc.id === alloc.id;
        }

        // Whether any text or icon of a bar node reaches into [startX, endX].
        private _decorationsInView(node: any, startX: number, endX: number): boolean {
            for (const icon of node._icons) {
                if (icon.x + icon.width >= startX && icon.x <= endX) return true;
            }
            for (const label of node._labels) {
                const width = this._labelWidth(label.text, label.font);
                const left = label.x - (label.align === 'left' ? 0 : label.align === 'right' ? width : width / 2);
                if (left + width >= startX && left <= endX) return true;
            }
            return false;
        }

        // Upper bound, in pixels, on how far a bar's texts and icons reach past its
        // ends, wherever they are set: the widths of all of them side by side.
        private _textReach(alloc: ResourceTimelineAllocation): number {
            const { gap, iconSize } = this._labelMetrics();
            let reach = 0;
            if (alloc.texts) {
                for (const position of BAR_TEXT_LABEL_ORDER) {
                    const t = barText(alloc, position);
                    if (t !== null) reach += gap + this._textWidth(t) + Math.abs(t.offsetX || 0);
                }
            }
            if (hasExtraTexts(alloc)) {
                for (const { t } of extraTexts(alloc)) reach += gap + this._textWidth(t) + Math.abs(t.offsetX || 0);
                // One of them can be moved out past a label merged with a neighbour's.
                const edge = this._edgeLabelState(alloc);
                if (edge.before !== null) reach += (alloc.startTime - edge.beforeTime) * this._pixelsPerMs + this._textWidth(edge.before) / 2;
                if (edge.shareEnd) reach += (edge.anchorTime - alloc.endTime) * this._pixelsPerMs + this._textWidth(barText(alloc, 'end')!) / 2;
            }
            if (alloc.icons) {
                for (const icon of alloc.icons) {
                    if (icon && icon.source && !icon.inside) reach += gap + (icon.size && icon.size > 0 ? icon.size : iconSize);
                }
            }
            return reach;
        }

        // The widest _textReach of a row, measured once until its lanes are
        // assigned again or the fonts change.
        private _rowTextReach(row: ResourceTimelineRowIndex): number {
            if (row.textReachGen !== this._decorGen) {
                let reach = 0;
                for (const alloc of row.items) reach = Math.max(reach, this._textReach(alloc));
                row.textReach = reach;
                row.textReachGen = this._decorGen;
            }
            return row.textReach!;
        }

        // Lays out the optional icons and texts around a single bar.
        // Text positions (alloc.texts):
        //   topStart/topCenter/topEnd -> over the main bar, bottom just above it:
        //       left-aligned at its start edge, centered on it, right-aligned at
        //       its end edge
        //   bottomStart/bottomCenter/bottomEnd -> the same under the main bar, top
        //       just below it
        //   start  -> right-aligned, ending just before the full span's left edge
        //   end    -> left-aligned, starting just after the full span's right edge
        // Icons share the above/below/start/end anchors and are laid out first;
        // texts are then pushed outward so they never overlap an icon at the same
        // anchor. Each text is then moved by its own offsetX/offsetY, and drawn in
        // its own color and font when it has them.
        // Icons also support 'center': drawn on top of the main bar, centered in
        // both axes, several of them side by side as one centered group. An icon
        // with `inside` set keeps its anchor but is placed within the main bar,
        // against the matching edge, without displacing anything outside it.
        // spanStartX/spanEndX are the outer edges of the drawn bar including any
        // start/end edge bars, so start/end decorations never overlap them.
        // Without `withIcons` - a bar below minBarWidthForLabels whose texts
        // alwaysShowBarTexts draws - only the texts are laid out.
        // The texts at the corners of the bar, its placed ones and those of its
        // sections come last, around all of that (see _layExtraTexts).
        private _buildBarDecorations(alloc: ResourceTimelineAllocation, node: any, barX: number, barEndX: number, spanStartX: number, spanEndX: number, barTop: number, barCenterY: number, barHeight: number, c: ResourceTimelineConfig, withIcons: boolean): void {
            const gap = c.barLabelGap;
            const barBottom = barTop + barHeight;
            const barCenterX = (barX + barEndX) / 2;

            // Outer edges, advanced as decorations are placed so multiple items at
            // the same position stack without overlapping.
            let startEdgeX = spanStartX;  // moves left for start-anchored items
            let endEdgeX = spanEndX;      // moves right for end-anchored items
            let aboveY = barTop - gap;    // bottom edge of the next above-anchored item
            let belowY = barBottom + gap; // top edge of the next below-anchored item

            // Inner edges for icons drawn inside the bar. Kept separate from the
            // outer ones so an inside icon never pushes a label away from the bar.
            let insideStartX = barX;
            let insideEndX = barEndX;
            let insideTopY = barTop;
            let insideBottomY = barBottom;

            // What the icons drawn on the bar reach, and the tallest ones beside
            // each end of it: the texts alwaysShowBarTexts draws keep clear of them.
            let onBarTop = barTop;
            let onBarBottom = barBottom;
            let startIconHeight = 0;
            let endIconHeight = 0;

            // With stickyBarLabels, the labels and icons above and below the bar
            // are drawn on one vertical line, `lineX`, kept within the bars area
            // as far as the bar allows (see _stickyCenter). It is chosen once the
            // widest of them that fits the bar is known; the above/below icons are
            // placed before that, at the bar's center, and moved over with the
            // labels once it is. One wider than the bar stays at the center, and
            // does not stop the others from moving. The center icons, drawn on the
            // bar, move on a line of their own (see below).
            // Not so, under alwaysShowBarTexts, for the side of the bar that has a
            // placed text: that one stays at its point and none may be left out, so
            // the others sliding over it would push it off its bar.
            const extras = hasExtraTexts(alloc);
            const placedOn = (side: 'top' | 'bottom') => extras && c.alwaysShowBarTexts
                && extraTexts(alloc).some(e => e.section === null && e.position === null && e.side === side);
            const stickyTop = c.stickyBarLabels && !placedOn('top');
            const stickyBottom = c.stickyBarLabels && !placedOn('bottom');
            let stickyIcons: any[] | null = null;

            // Center-anchored icons are measured in the loop below and placed
            // after it, once the group's total width is known.
            let centered: { source: string; width: number; height: number }[] | null = null;
            let centeredWidth = 0;
            if (withIcons && alloc.icons && alloc.icons.length) {
                const defaultSize = c.barIconSize;
                for (const icon of alloc.icons) {
                    if (!icon || !icon.source) continue;
                    const img = this._getImage(icon.source);
                    // Skip until the image has loaded (natural size unknown until
                    // then); its onload triggers a re-render.
                    if (!img || !img.complete || img.naturalWidth === 0) continue;

                    const box = icon.size && icon.size > 0 ? icon.size : defaultSize;
                    // Fit within the square box, preserving aspect ratio.
                    const ratio = img.naturalWidth / img.naturalHeight;
                    let w = box, h = box;
                    if (ratio >= 1) {
                        h = box / ratio;
                    } else {
                        w = box * ratio;
                    }

                    const pos = String(icon.position || 'start').toLowerCase();
                    if (pos === 'center') {
                        if (centered === null) centered = [];
                        else centeredWidth += gap;
                        centered.push({ source: icon.source, width: w, height: h });
                        centeredWidth += w;
                        continue;
                    }

                    let x, y;
                    if (icon.inside) {
                        x = pos === 'end' ? insideEndX - gap - w
                            : pos === 'above' || pos === 'below' ? barCenterX - w / 2
                            : insideStartX + gap;
                        // It gives way to a section's text that alwaysShowBarTexts
                        // draws cut off, which has nowhere else to go.
                        if (c.alwaysShowBarTexts && this._coversCutOffText(node, x, x + w)) continue;
                        if (pos === 'end') {
                            y = barCenterY - h / 2;
                            insideEndX = x;
                        } else if (pos === 'above') {
                            y = insideTopY + gap;
                            insideTopY = y + h;
                        } else if (pos === 'below') {
                            y = insideBottomY - gap - h;
                            insideBottomY = y;
                        } else { // 'start' (default)
                            y = barCenterY - h / 2;
                            insideStartX = x + w;
                        }
                        onBarTop = Math.min(onBarTop, y);
                        onBarBottom = Math.max(onBarBottom, y + h);
                    } else if (pos === 'end') {
                        x = endEdgeX + gap;
                        y = barCenterY - h / 2;
                        endEdgeX = x + w;
                        endIconHeight = Math.max(endIconHeight, h);
                    } else if (pos === 'above') {
                        x = barCenterX - w / 2;
                        y = aboveY - h;
                        aboveY -= h + gap;
                    } else if (pos === 'below') {
                        x = barCenterX - w / 2;
                        y = belowY;
                        belowY += h + gap;
                    } else { // 'start' (default)
                        x = startEdgeX - gap - w;
                        y = barCenterY - h / 2;
                        startEdgeX = x;
                        startIconHeight = Math.max(startIconHeight, h);
                    }
                    const placed = { source: icon.source, x, y, width: w, height: h };
                    node.icons = node._icons;
                    node._icons.push(placed);
                    if ((stickyTop && pos === 'above') || (stickyBottom && pos === 'below')) {
                        (stickyIcons || (stickyIcons = [])).push(placed);
                    }
                }
            }

            // Past the boxes of the icons rather than the images fitted in them, so
            // every line is where the lane pass has it.
            if (extras) {
                const box = this._decorationBox(alloc);
                aboveY = barTop - (withIcons ? box.aboveRun : box.bareAbove);
                belowY = barBottom + (withIcons ? box.belowRun : box.bareBelow);
            }

            // The texts aligned with an edge of the bar; with stickyBarLabels,
            // held the label gap in from the edge of the bars area the bar
            // reaches past (see _stickyEdge). Placed ahead of the centered ones,
            // which keep clear of them.
            const topStart = barText(alloc, 'topStart');
            const topEnd = barText(alloc, 'topEnd');
            const bottomStart = barText(alloc, 'bottomStart');
            const bottomEnd = barText(alloc, 'bottomEnd');
            let topStartX = topStart !== null ? this._stickyEdge(topStart, barX, barEndX, stickyTop, false) : 0;
            let topEndX = topEnd !== null ? this._stickyEdge(topEnd, barX, barEndX, stickyTop, true) : 0;
            let bottomStartX = bottomStart !== null ? this._stickyEdge(bottomStart, barX, barEndX, stickyBottom, false) : 0;
            let bottomEndX = bottomEnd !== null ? this._stickyEdge(bottomEnd, barX, barEndX, stickyBottom, true) : 0;

            // Only what is on the line moves; a label wider than the bar keeps
            // the bar's center (see _stickyCenter).
            const topCenter = barText(alloc, 'topCenter');
            const bottomCenter = barText(alloc, 'bottomCenter');
            let aboveX = barCenterX;
            let belowX = barCenterX;
            const aboveMoves = stickyTop && topCenter !== null;
            const belowMoves = stickyBottom && bottomCenter !== null;
            if (stickyIcons !== null || aboveMoves || belowMoves) {
                const room = barEndX - barX;
                const aboveWidth = aboveMoves ? this._textWidth(topCenter!) : 0;
                const belowWidth = belowMoves ? this._textWidth(bottomCenter!) : 0;
                let lineWidth = 0;
                if (stickyIcons !== null) {
                    for (const icon of stickyIcons) {
                        if (icon.width < room && icon.width > lineWidth) lineWidth = icon.width;
                    }
                }
                if (aboveWidth < room && aboveWidth > lineWidth) lineWidth = aboveWidth;
                if (belowWidth < room && belowWidth > lineWidth) lineWidth = belowWidth;
                if (lineWidth > 0) {
                    // The line slides between the edge-aligned texts on the lines
                    // of the centered texts moving with it, so a long bar never
                    // draws its centered text over an edge-aligned one held in at
                    // the same edge of the view. With no room between them it
                    // slides within the bar, and the edge-aligned text it would
                    // overlap is left out (see _placeLineText).
                    let lo = barX;
                    let hi = barEndX;
                    if (aboveWidth > 0 && aboveWidth < room) {
                        if (topStart !== null) lo = Math.max(lo, this._textLeft(topStart, topStartX, 'left') + this._textWidth(topStart) + gap);
                        if (topEnd !== null) hi = Math.min(hi, this._textLeft(topEnd, topEndX, 'right') - gap);
                    }
                    if (belowWidth > 0 && belowWidth < room) {
                        if (bottomStart !== null) lo = Math.max(lo, this._textLeft(bottomStart, bottomStartX, 'left') + this._textWidth(bottomStart) + gap);
                        if (bottomEnd !== null) hi = Math.min(hi, this._textLeft(bottomEnd, bottomEndX, 'right') - gap);
                    }
                    if (!this._fitsWithin(lineWidth, lo, hi)) {
                        lo = barX;
                        hi = barEndX;
                    }
                    const lineX = this._stickyCenter(barCenterX, lineWidth, lo, hi);
                    const dx = lineX - barCenterX;
                    if (dx !== 0) {
                        if (stickyIcons !== null) {
                            for (const icon of stickyIcons) {
                                if (icon.width < room) icon.x += dx;
                            }
                        }
                        if (aboveMoves && aboveWidth < room) aboveX = lineX;
                        if (belowMoves && belowWidth < room) belowX = lineX;
                    }
                }
            }

            if (centered !== null) {
                // The center group stays clear of the icons inside the bar's start
                // and end: centered on the bar while that keeps it clear of them,
                // else moved in just far enough, and with stickyBarLabels it slides
                // between those, not between the bar's own edges. Sections'
                // centered content moved off center then makes room for it (see
                // _avoidCenteredSections).
                const roomLo = insideStartX + gap;
                const roomHi = insideEndX - gap;
                const groupX = c.stickyBarLabels
                    ? this._stickyCenter(barCenterX, centeredWidth, roomLo, roomHi)
                    : this._clampCenter(barCenterX, centeredWidth, roomLo, roomHi);
                const left = groupX - centeredWidth / 2;
                // Under alwaysShowBarTexts a section's text stays, so the icons it
                // could not step aside for are the ones left out.
                if (c.alwaysShowBarTexts && this._centeredSections.length && alloc.sections && alloc.sections.length
                    && !this._centeredTextsClear(left, left + centeredWidth, gap)) {
                    centered = [];
                }
                let x = left;
                if (centered.length) node.icons = node._icons;
                for (const icon of centered) {
                    node._icons.push({
                        source: icon.source,
                        x, y: barCenterY - icon.height / 2,
                        width: icon.width, height: icon.height
                    });
                    onBarTop = Math.min(onBarTop, barCenterY - icon.height / 2);
                    onBarBottom = Math.max(onBarBottom, barCenterY + icon.height / 2);
                    x += icon.width + gap;
                }
                if (centered.length && this._centeredSections.length && alloc.sections && alloc.sections.length) {
                    this._avoidCenteredSections(node, left, left + centeredWidth, gap);
                }
            }

            const labels = node._labels;
            if (alloc.texts || extras) {
                const edge = this._edgeLabelState(alloc);
                let shifts: ResourceTimelineTextArrangement | null = null;
                if (c.alwaysShowBarTexts) {
                    // No text is left out, so the lines above and below the bar
                    // move out past an icon on the bar that is higher than it.
                    aboveY = Math.min(aboveY, onBarTop - gap);
                    belowY = Math.max(belowY, onBarBottom + gap);
                    const at = this._anchorScratch || (this._anchorScratch = {
                        aboveRun: 0, belowRun: 0, startIcons: 0, endIcons: 0, startIconHeight: 0, endIconHeight: 0,
                        topStart: 0, topCenter: 0, topEnd: 0, bottomStart: 0, bottomCenter: 0, bottomEnd: 0
                    });
                    at.aboveRun = barTop - aboveY;
                    at.belowRun = belowY - barBottom;
                    at.startIcons = spanStartX - startEdgeX;
                    at.endIcons = endEdgeX - spanEndX;
                    at.startIconHeight = startIconHeight;
                    at.endIconHeight = endIconHeight;
                    at.topStart = topStartX - barX;
                    at.topCenter = aboveX - barX;
                    at.topEnd = topEndX - barX;
                    at.bottomStart = bottomStartX - barX;
                    at.bottomCenter = belowX - barX;
                    at.bottomEnd = bottomEndX - barX;
                    // The texts of a line held in view by stickyBarLabels can end up
                    // over each other where too little of the bar is in view for
                    // them. None may be left out, so they go side by side instead.
                    if (barX < c.resourceAxisWidth + gap || barEndX > this._viewportW - gap) {
                        if (stickyTop) this._spreadStickyLine(alloc, at, true, barX, barEndX);
                        if (stickyBottom) this._spreadStickyLine(alloc, at, false, barX, barEndX);
                    }
                    topStartX = barX + at.topStart;
                    aboveX = barX + at.topCenter;
                    topEndX = barX + at.topEnd;
                    bottomStartX = barX + at.bottomStart;
                    belowX = barX + at.bottomCenter;
                    bottomEndX = barX + at.bottomEnd;
                    shifts = this._arrangeTexts(alloc, this._pixelsPerMs, withIcons, edge, at);
                }
                this._placeLineTexts(labels, aboveY, 'bottom', topCenter, aboveX, topStart, topStartX, topEnd, topEndX, shifts);
                this._placeLineTexts(labels, belowY, 'top', bottomCenter, belowX, bottomStart, bottomStartX, bottomEnd, bottomEndX, shifts);
                // A start text the bar before already draws, or an end text shared
                // with the bar after - drawn once, centered in the gap between them
                // (see _resolveSharedEdgeLabels).
                const start = barText(alloc, 'start');
                if (start !== null && !edge.hideStart) {
                    labels.push(this._barTextLabel(start, startEdgeX - gap, barCenterY, 'right', 'middle', shifts ? shifts.start : 0));
                }
                const end = barText(alloc, 'end');
                if (end !== null) {
                    if (edge.shareEnd) {
                        labels.push(this._sharedEndLabel(alloc, edge, barCenterY));
                    } else {
                        labels.push(this._barTextLabel(end, endEdgeX + gap, barCenterY, 'left', 'middle', shifts ? shifts.end : 0));
                    }
                }
                if (extras) {
                    // What they keep clear of: what _arrangeTexts has just set apart,
                    // or else all that is drawn around and on the bar.
                    const boxes = this._lineTextBoxes;
                    if (!c.alwaysShowBarTexts) this._drawnBoxes(node, barX, barTop, boxes);
                    const laid = this._layExtraTexts(alloc, this._pixelsPerMs, withIcons, edge, boxes,
                        c.alwaysShowBarTexts ? 'push' : 'drop', spanStartX - startEdgeX, endEdgeX - spanEndX, barX, null);
                    for (const l of laid) {
                        const label = this._barTextLabel(l.t, barX + l.x, barTop + l.y, l.align, l.baseline, l.shift);
                        labels.push(label);
                        if (c.alwaysShowBarTexts && l.baseline === 'middle') this._dropIconsUnder(node, label);
                    }
                }
            }
            if (labels.length) node.labels = labels;
        }

        // The boxes of the texts and icons a bar node has so far, as left, right,
        // top, bottom runs from the bar's top start corner.
        private _drawnBoxes(node: any, barX: number, barTop: number, boxes: number[]): void {
            boxes.length = 0;
            for (const icon of node._icons) {
                boxes.push(icon.x - barX, icon.x + icon.width - barX, icon.y - barTop, icon.y + icon.height - barTop);
            }
            for (const label of node._labels) {
                const { left, right, top, bottom } = this._labelBox(label);
                boxes.push(left - barX, right - barX, top - barTop, bottom - barTop);
            }
        }

        private _labelBox(label: any): { left: number; right: number; top: number; bottom: number } {
            const width = this._labelWidth(label.text, label.font);
            const height = this._textLineHeight(label, this._labelMetrics());
            const left = label.x - (label.align === 'left' ? 0 : label.align === 'right' ? width : width / 2);
            const top = label.y - (label.baseline === 'top' ? 0 : label.baseline === 'bottom' ? height : height / 2);
            return { left, right: left + width, top, bottom: top + height };
        }

        // Leaves out the icons a text on the bar's center line would be drawn over:
        // alwaysShowBarTexts forces the texts alone.
        private _dropIconsUnder(node: any, label: any): void {
            const { left, right, top, bottom } = this._labelBox(label);
            for (let i = node._icons.length - 1; i >= 0; i--) {
                const icon = node._icons[i];
                if (icon.x < right && icon.x + icon.width > left && icon.y < bottom && icon.y + icon.height > top) node._icons.splice(i, 1);
            }
            if (!node._icons.length) node.icons = null;
        }

        // Lays out the texts of a bar besides its eight fixed ones - at its corners,
        // placed along it, and around its sections - from the bar's top start corner,
        // at the given scale in pixels per ms. `boxes` holds what is there already,
        // and takes each text laid. Where one is in the way:
        //   'drop'  -> the text is left out, as on a line of the fixed ones
        //   'push'  -> it is moved on along its line until it is clear, for
        //              alwaysShowBarTexts, which leaves none out
        //   'claim' -> it counts where it is: the room the lane pass keeps for
        //              'drop', whichever of them that turns out to draw
        // A section's texts are on the line nearest the bar and the bar's own on the
        // next one, or all on one line without stackOnLabelCollision or
        // stackLabelClearance (see _measureDecorations). The texts at the start or
        // end side sit one after the other, away from the bar or section; those of a
        // section that reaches the end of the bar there follow the bar's own, past its
        // delay bar and icons. All keep clear of a label merged with a neighbour's by
        // collapseMatchingEdgeLabels, which `edge` has. The scene passes `barX`, for
        // the offsets of the texts and for stickyBarLabels to hold the ones of a section
        // in view (without `hold`, they are not); the lane pass passes null and `out`,
        // for how far they reach.
        private _layExtraTexts(alloc: ResourceTimelineAllocation, scale: number, withIcons: boolean, edge: ResourceTimelineEdgeLabels, boxes: number[],
            mode: 'drop' | 'push' | 'claim', startIcons: number, endIcons: number, barX: number | null, out: ResourceTimelineSpan | null, hold = true): ResourceTimelineLaidText[] {
            const c = this.config;
            const metrics = this._labelMetrics();
            const gap = metrics.gap;
            const leading = textLeading(metrics);
            const box = this._decorationBox(alloc);
            const width = (alloc.endTime - alloc.startTime) * scale;
            const height = alloc.height && alloc.height > 0 ? alloc.height : c.barHeight;
            const startEdge = alloc.startBar && alloc.startBar.duration > 0 ? alloc.startBar.duration * scale : 0;
            const endEdge = alloc.endBar && alloc.endBar.duration > 0 ? alloc.endBar.duration * scale : 0;
            const above = -(withIcons ? box.aboveRun : box.bareAbove);
            const below = height + (withIcons ? box.belowRun : box.bareBelow);
            const start = edge.hideStart ? null : barText(alloc, 'start');
            const end = edge.shareEnd ? null : barText(alloc, 'end');
            const held = boxes.length;

            // Drawn once in the gap before or after the bar, on its center line.
            const merged = (t: ResourceTimelineBarText, time: number) => {
                const left = this._textLeft(t, (time - alloc.startTime) * scale, 'center') - (barX !== null ? 0 : t.offsetX || 0);
                const lineHeight = this._textLineHeight(t, metrics);
                const top = (height - lineHeight) / 2 + (barX !== null ? t.offsetY || 0 : 0);
                boxes.push(left, left + this._textWidth(t), top, top + lineHeight);
            };
            if (edge.before !== null) merged(edge.before, edge.beforeTime);
            if (edge.shareEnd && edge !== NO_EDGE_TEXTS) merged(barText(alloc, 'end')!, edge.anchorTime);

            if (mode === 'push' && alloc.sections) {
                // The content of a section stays in it, wherever it is drawn there.
                for (const section of alloc.sections) {
                    if (!section || !(section.text || section.icon)) continue;
                    const span = this._sectionSpan(alloc, section);
                    if (span !== null) boxes.push((span.start - alloc.startTime) * scale, (span.end - alloc.startTime) * scale, 0, height);
                }
            }

            const sticky = hold && barX !== null && c.stickyBarLabels;
            const laid: ResourceTimelineLaidText[] = [];
            let owner: ResourceTimelineBarSection | null = null;
            let lo = 0;
            let hi = width;
            // Where the bar is drawn to past its end, its delay bar included.
            const drawnAfter = Math.max(endEdge, c.minBarWidth - width);
            // How far past the two ends of the bar what is beside it reaches so far,
            // and past those of a section within it.
            let barBefore = startEdge + startIcons + (start !== null ? gap + this._textWidth(start) : 0);
            let barAfter = drawnAfter + endIcons + (end !== null ? gap + this._textWidth(end) : 0);
            let before = 0;
            let after = 0;
            // Whether the owner reaches the start, and the end, of the bar.
            let atStart = true;
            let atEnd = true;
            let empty = false;
            for (const { t, section, position, side } of extraTexts(alloc)) {
                if (section !== owner) {
                    owner = section;
                    const span = this._sectionSpan(alloc, section!);
                    empty = span === null;
                    if (span !== null) {
                        lo = (span.start - alloc.startTime) * scale;
                        hi = (span.end - alloc.startTime) * scale;
                        atStart = span.start === alloc.startTime;
                        atEnd = span.end === alloc.endTime;
                    }
                    before = after = 0;
                }
                if (empty) continue;

                const textWidth = this._textWidth(t);
                const textHeight = this._textLineHeight(t, metrics);
                const onLine = side === 'top' || side === 'bottom';
                let x: number;
                let align: 'left' | 'center' | 'right';
                let direction: number;
                if (side === 'start' || position === 'topBefore' || position === 'bottomBefore') {
                    x = lo - (onLine ? 0 : atStart ? barBefore : before) - gap;
                    align = 'right';
                    direction = -1;
                } else if (side === 'end' || position === 'topAfter' || position === 'bottomAfter') {
                    x = hi + (onLine ? 0 : atEnd ? barAfter : after) + gap;
                    align = 'left';
                    direction = 1;
                } else if (position === 'topStart' || position === 'bottomStart') {
                    x = sticky ? this._stickyEdge(t, barX! + lo, barX! + hi, true, false) - barX! : lo;
                    align = 'left';
                    direction = -1;
                } else if (position === 'topEnd' || position === 'bottomEnd') {
                    x = sticky ? this._stickyEdge(t, barX! + lo, barX! + hi, true, true) - barX! : hi;
                    align = 'right';
                    direction = 1;
                } else {
                    if (position !== null) {
                        x = sticky ? this._stickySectionCenter(section!, side === 'top', barX! + lo, barX! + hi) - barX! : (lo + hi) / 2;
                        align = 'center';
                    } else {
                        x = this._placedTextX(alloc, t, lo, hi, scale);
                        const to = String((t as ResourceTimelineBarPlacedText).align || 'center').toLowerCase();
                        align = to === 'start' ? 'left' : to === 'end' ? 'right' : 'center';
                    }
                    direction = x < width / 2 ? -1 : 1;
                }

                const baseline = side === 'top' ? 'bottom' : side === 'bottom' ? 'top' : 'middle';
                const y = side === 'top' ? above + (section !== null ? box.sectionAbove : 0)
                    : side === 'bottom' ? below - (section !== null ? box.sectionBelow : 0)
                    : height / 2;
                const anchor = this._textLeft(t, x, align) - (barX !== null ? 0 : t.offsetX || 0);
                const top = y + (barX !== null ? t.offsetY || 0 : 0) - (side === 'top' ? textHeight : side === 'bottom' ? 0 : textHeight / 2);
                let left = anchor;

                // On a bar shorter than its font, a text over the bar, or over a delay
                // bar of it, is as unreadable as one in a section of it (see
                // _buildSectionContent).
                if (mode === 'drop' && !onLine && this._textFontSize(t, metrics) > height
                    && left < width + drawnAfter && left + textWidth > -startEdge) continue;

                let blocked = false;
                // Each move clears at least one box for good.
                for (let moved = mode !== 'claim'; moved;) {
                    moved = false;
                    for (let i = 0; i < boxes.length; i += 4) {
                        if (top + leading >= boxes[i + 3] || boxes[i + 2] + leading >= top + textHeight) continue;
                        if (left >= boxes[i + 1] + gap - TEXT_TOLERANCE || left + textWidth <= boxes[i] - gap + TEXT_TOLERANCE) continue;
                        blocked = true;
                        if (mode === 'drop') break;
                        left = direction < 0 ? boxes[i] - gap - textWidth : boxes[i + 1] + gap;
                        moved = true;
                    }
                }
                if (blocked && mode === 'drop') continue;
                if (blocked && sticky) {
                    // The room claimed on the lane is that of the texts at their
                    // own places, so they go back there to be moved from.
                    boxes.length = held;
                    return this._layExtraTexts(alloc, scale, withIcons, edge, boxes, mode, startIcons, endIcons, barX, out, false);
                }

                boxes.push(left, left + textWidth, top, top + textHeight);
                laid.push({ t, x, y, align, baseline, shift: left - anchor });
                if (!onLine) {
                    if (side === 'start') {
                        if (atStart) barBefore += gap + textWidth;
                        else before += gap + textWidth;
                    } else if (atEnd) {
                        barAfter += gap + textWidth;
                    } else {
                        after += gap + textWidth;
                    }
                }
                if (out !== null) {
                    out.lead = Math.max(out.lead, -left);
                    out.trail = Math.max(out.trail, left + textWidth - width);
                }
            }
            return laid;
        }

        // Where a placed text of the top or bottom side is anchored along the bar, or
        // along the section spanning [lo, hi] of it: at its time, else its
        // percentage, else the center, never past either end.
        private _placedTextX(alloc: ResourceTimelineAllocation, t: ResourceTimelineBarPlacedText, lo: number, hi: number, scale: number): number {
            let x = (lo + hi) / 2;
            if (typeof t.time === 'number' && Number.isFinite(t.time)) x = (t.time - alloc.startTime) * scale;
            else if (typeof t.percent === 'number' && Number.isFinite(t.percent)) x = lo + (hi - lo) * t.percent / 100;
            return Math.min(hi, Math.max(lo, x));
        }

        // Where stickyBarLabels draws the centered text above (`onTop`) or below a
        // section spanning [lo, hi]: held in view within it, between its start and
        // end texts on that line where there is room for it there.
        private _stickySectionCenter(section: ResourceTimelineBarSection, onTop: boolean, lo: number, hi: number): number {
            const gap = this.config.barLabelGap;
            const width = this._textWidth(barText(section, onTop ? 'topCenter' : 'bottomCenter')!);
            const start = barText(section, onTop ? 'topStart' : 'bottomStart');
            const end = barText(section, onTop ? 'topEnd' : 'bottomEnd');
            let from = lo;
            let to = hi;
            if (start !== null) from = Math.max(from, this._textLeft(start, this._stickyEdge(start, lo, hi, true, false), 'left') + this._textWidth(start) + gap);
            if (end !== null) to = Math.min(to, this._textLeft(end, this._stickyEdge(end, lo, hi, true, true), 'right') - gap);
            if (!this._fitsWithin(width, from, to)) {
                from = lo;
                to = hi;
            }
            return this._stickyCenter((lo + hi) / 2, width, from, to);
        }

        // The scene label of a bar text whose anchor its position puts at (x, y):
        // moved by the text's offsets, in its color and font when it has them.
        // `shift` is how far _arrangeTexts moves it along its line.
        private _barTextLabel(t: ResourceTimelineBarText, x: number, y: number, align: 'left' | 'center' | 'right', baseline: 'top' | 'middle' | 'bottom', shift = 0): any {
            return {
                text: t.text,
                x: x + (t.offsetX || 0) + shift,
                y: y + (t.offsetY || 0),
                align,
                baseline,
                color: t.color || null,
                font: this._textFont(t)
            };
        }

        // The left edge of a bar text drawn `align`ed at anchor `x`, moved by its
        // horizontal offset.
        private _textLeft(t: ResourceTimelineBarText, x: number, align: 'left' | 'center' | 'right'): number {
            const ax = x + (t.offsetX || 0);
            if (align === 'left') return ax;
            const width = this._textWidth(t);
            return align === 'right' ? ax - width : ax - width / 2;
        }

        // Draws the texts of the line above (baseline 'bottom') or below
        // (baseline 'top') a bar: the centered one, then the start-aligned one,
        // then the end-aligned one, each left out where it would overlap one
        // drawn before it - on a bar too narrow for all three, the earlier one
        // in the order that names the bar is the one kept. A line of one text is
        // drawn without measuring it, and so is every line under
        // alwaysShowBarTexts, which sets them apart instead (see _arrangeTexts).
        private _placeLineTexts(labels: any[], y: number, baseline: 'top' | 'bottom',
            center: ResourceTimelineBarText | null, centerX: number,
            start: ResourceTimelineBarText | null, startX: number,
            end: ResourceTimelineBarText | null, endX: number,
            shifts: ResourceTimelineTextArrangement | null): void {
            const count = (center !== null ? 1 : 0) + (start !== null ? 1 : 0) + (end !== null ? 1 : 0);
            if (count === 0) return;
            if (count === 1 || this.config.alwaysShowBarTexts) {
                const onTop = baseline === 'bottom';
                const startShift = shifts ? (onTop ? shifts.topStart : shifts.bottomStart) : 0;
                const endShift = shifts ? (onTop ? shifts.topEnd : shifts.bottomEnd) : 0;
                if (center !== null) labels.push(this._barTextLabel(center, centerX, y, 'center', baseline));
                if (start !== null) labels.push(this._barTextLabel(start, startX, y, 'left', baseline, startShift));
                if (end !== null) labels.push(this._barTextLabel(end, endX, y, 'right', baseline, endShift));
                return;
            }
            const boxes = this._lineTextBoxes;
            boxes.length = 0;
            this._placeLineText(labels, boxes, center, centerX, y, 'center', baseline);
            this._placeLineText(labels, boxes, start, startX, y, 'left', baseline);
            this._placeLineText(labels, boxes, end, endX, y, 'right', baseline);
        }

        // Draws one text of a line unless its box overlaps one of `boxes` - the
        // texts of the line drawn so far, as left, right, top, bottom runs - and
        // adds its own box when it is drawn.
        private _placeLineText(labels: any[], boxes: number[], t: ResourceTimelineBarText | null, x: number, y: number,
            align: 'left' | 'center' | 'right', baseline: 'top' | 'bottom'): void {
            if (t === null) return;
            const left = this._textLeft(t, x, align);
            const right = left + this._textWidth(t);
            const height = this._textLineHeight(t, this._labelMetrics());
            const ay = y + (t.offsetY || 0);
            const top = baseline === 'bottom' ? ay - height : ay;
            const bottom = top + height;
            for (let i = 0; i < boxes.length; i += 4) {
                if (left < boxes[i + 1] && boxes[i] < right && top < boxes[i + 3] && boxes[i + 2] < bottom) return;
            }
            boxes.push(left, right, top, bottom);
            labels.push(this._barTextLabel(t, x, y, align, baseline));
        }

        // Where a top or bottom text aligned with an edge of its bar - the start
        // edge, or with `atEnd` the end one - is anchored: at that edge, or with
        // stickyBarLabels, while the bar reaches past the edge of the bars area
        // on that side, held the label gap in from it (the way _stickyCenter
        // holds a centered one), but never so far that the text would leave its
        // bar past the other edge, so it leaves the view with its bar. A text
        // wider than its bar stays at the edge.
        private _stickyEdge(t: ResourceTimelineBarText, barX: number, barEndX: number, sticky: boolean, atEnd: boolean): number {
            const edgeX = atEnd ? barEndX : barX;
            if (!sticky) return edgeX;
            const width = this._textWidth(t);
            if (width > barEndX - barX) return edgeX;
            const pad = this.config.barLabelGap;
            if (atEnd) {
                const viewMax = this._viewportW - pad;
                return edgeX > viewMax ? Math.max(viewMax, barX + width) : edgeX;
            }
            const viewMin = this.config.resourceAxisWidth + pad;
            return edgeX < viewMin ? Math.min(viewMin, barEndX - width) : edgeX;
        }

        // Sets the texts of the line above (`onTop`) or below a bar side by side
        // where the anchors stickyBarLabels gave them (`at`, from the bar's start)
        // would draw one over another: as one run held in view like a centered text
        // (see _stickyCenter), so it leaves the view with its bar. A run wider than
        // the bar goes back to the bar's own edges and center, for _arrangeTexts to
        // set apart.
        private _spreadStickyLine(alloc: ResourceTimelineAllocation, at: ResourceTimelineTextAnchors, onTop: boolean, barX: number, barEndX: number): void {
            const startKey = onTop ? 'topStart' : 'bottomStart';
            const centerKey = onTop ? 'topCenter' : 'bottomCenter';
            const endKey = onTop ? 'topEnd' : 'bottomEnd';
            const start = barText(alloc, startKey);
            const center = barText(alloc, centerKey);
            const end = barText(alloc, endKey);
            if (!this._textsMeet(start, at[startKey], 'left', center, at[centerKey], 'center')
                && !this._textsMeet(center, at[centerKey], 'center', end, at[endKey], 'right')
                && !this._textsMeet(start, at[startKey], 'left', end, at[endKey], 'right')) return;

            const gap = this.config.barLabelGap;
            const startWidth = start !== null ? this._textWidth(start) + gap : 0;
            const centerWidth = center !== null ? this._textWidth(center) + gap : 0;
            const endWidth = end !== null ? this._textWidth(end) + gap : 0;
            const width = startWidth + centerWidth + endWidth - gap;
            const room = barEndX - barX;
            if (!this._fitsWithin(width, barX, barEndX)) {
                at[startKey] = 0;
                at[centerKey] = room / 2;
                at[endKey] = room;
                return;
            }
            const left = this._stickyCenter((barX + barEndX) / 2, width, barX, barEndX) - width / 2 - barX;
            at[startKey] = left;
            at[centerKey] = left + startWidth + (centerWidth - gap) / 2;
            at[endKey] = left + width;
        }

        // Whether two texts of a line, anchored at `ax` and `bx`, come closer than
        // the label gap. One moved off the line by its offset is out of the way.
        private _textsMeet(a: ResourceTimelineBarText | null, ax: number, aAlign: 'left' | 'center' | 'right',
            b: ResourceTimelineBarText | null, bx: number, bAlign: 'left' | 'center' | 'right'): boolean {
            if (a === null || b === null) return false;
            const metrics = this._labelMetrics();
            const height = Math.max(this._textLineHeight(a, metrics), this._textLineHeight(b, metrics));
            if (Math.abs((a.offsetY || 0) - (b.offsetY || 0)) >= height) return false;
            const aLeft = this._textLeft(a, ax, aAlign);
            const bLeft = this._textLeft(b, bx, bAlign);
            const clear = metrics.gap - TEXT_TOLERANCE;
            return aLeft < bLeft + this._textWidth(b) + clear && bLeft < aLeft + this._textWidth(a) + clear;
        }

        // Whether [left, right] on a bar covers a section's text drawn cut off (see
        // _buildSectionContent), which stays whatever is in its way.
        private _coversCutOffText(node: any, left: number, right: number): boolean {
            for (const label of node._labels) {
                const clip = label.clip;
                if (!clip) continue;
                const start = Math.max(clip.x, label.x);
                const end = Math.min(clip.x + clip.width, label.x + this._labelWidth(label.text));
                if (left < end && right > start) return true;
            }
            return false;
        }

        // Where stickyBarLabels draws content `width` pixels wide that is centered
        // at `centerX` within [lo, hi] - a bar's or a section's span: where it is
        // while all of it is in the bars area and the label gap clear of its
        // edges, held that gap in from an edge it would come closer to (the way a
        // date-row label keeps its padding while pinned within its period), but
        // never out past `lo` or `hi`, so it leaves the view with the edge of its
        // bar. Content wider than [lo, hi] has nowhere to slide and stays
        // centered; content wider than the bars area is centered in it, showing
        // as much of it as the area holds.
        private _stickyCenter(centerX: number, width: number, lo: number, hi: number): number {
            if (!this._fitsWithin(width, lo, hi)) return centerX;
            const half = width / 2;
            const c = this.config;
            const pad = c.barLabelGap;
            const viewMin = c.resourceAxisWidth + pad + half;
            const viewMax = this._viewportW - pad - half;
            let x = centerX;
            if (viewMax < viewMin) x = (c.resourceAxisWidth + this._viewportW) / 2;
            else if (x < viewMin) x = viewMin;
            else if (x > viewMax) x = viewMax;
            return this._clampCenter(x, width, lo, hi);
        }

        // Whether content `width` pixels wide fits within [lo, hi]: the test
        // _clampCenter makes, so a caller that checks it first never disagrees
        // with where that puts the content.
        private _fitsWithin(width: number, lo: number, hi: number): boolean {
            const half = width / 2;
            return lo + half <= hi - half;
        }

        // Where content `width` pixels wide that is centered at `centerX` lands
        // when kept within [lo, hi]: where it is while all of it is inside, else
        // moved in just far enough. Content wider than [lo, hi] has nowhere to
        // move and stays at `centerX`.
        private _clampCenter(centerX: number, width: number, lo: number, hi: number): number {
            if (!this._fitsWithin(width, lo, hi)) return centerX;
            const half = width / 2;
            const min = lo + half;
            const max = hi - half;
            return centerX < min ? min : centerX > max ? max : centerX;
        }

        // Whether every section text on the bar's center line has room beside the
        // bar's center icon group, spanning [left, right], where
        // _avoidCenteredSections would move it.
        private _centeredTextsClear(left: number, right: number, gap: number): boolean {
            for (const group of this._centeredSections) {
                const half = group.width / 2;
                if (!group.text || !(group.center - half < right && group.center + half > left)) continue;
                if (left - gap - group.width < group.lo && right + gap + group.width > group.hi) return false;
            }
            return true;
        }

        // Moves the sections' centered groups placed off their section's center
        // on the bar's center line (see _buildSectionContent) off the bar's
        // center icon group, spanning [left, right]: to a side of it that still
        // lies within the section's room - the one left in the bars area when
        // only one of them is, else the nearer one - or, when neither does, out
        // of the scene, so the two never draw over each other.
        private _avoidCenteredSections(node: any, left: number, right: number, gap: number): void {
            const viewLo = this.config.resourceAxisWidth;
            const viewHi = this._viewportW;
            for (const group of this._centeredSections) {
                const half = group.width / 2;
                if (!(group.center - half < right && group.center + half > left)) continue;
                const before = left - gap - half;
                const after = right + gap + half;
                const fitsBefore = before - half >= group.lo;
                const fitsAfter = after + half <= group.hi;
                let to: number | null = null;
                if (fitsBefore && fitsAfter) {
                    const seenBefore = before - half >= viewLo && before + half <= viewHi;
                    const seenAfter = after - half >= viewLo && after + half <= viewHi;
                    if (seenBefore !== seenAfter) {
                        to = seenBefore ? before : after;
                    } else {
                        to = Math.abs(before - group.center) <= Math.abs(after - group.center) ? before : after;
                    }
                } else if (fitsBefore) {
                    to = before;
                } else if (fitsAfter) {
                    to = after;
                }
                if (to === null) {
                    if (group.icon) node._icons.splice(node._icons.indexOf(group.icon), 1);
                    if (group.text) {
                        node._labels.splice(node._labels.indexOf(group.text), 1);
                    }
                    continue;
                }
                const dx = to - group.center;
                if (group.icon) group.icon.x += dx;
                if (group.text) group.text.x += dx;
                group.center = to;
            }
            if (!node._icons.length) node.icons = null;
            if (!node._labels.length) node.labels = null;
        }

        // The end text a bar shares with the next one, centered in the gap
        // between them on the line both are drawn on, in the end text's style.
        private _sharedEndLabel(alloc: ResourceTimelineAllocation, edge: ResourceTimelineEdgeLabels, centerY: number): any {
            return this._barTextLabel(barText(alloc, 'end')!, this.getTimeToX(edge.anchorTime), centerY, 'center', 'middle');
        }

        // Whether a shared end text (see _sharedEndLabel) reaches into the bars
        // area between `startX` and `endX`, by its own drawn width.
        private _sharedEndLabelInView(alloc: ResourceTimelineAllocation, edge: ResourceTimelineEdgeLabels, startX: number, endX: number): boolean {
            const end = barText(alloc, 'end')!;
            const x = this.getTimeToX(edge.anchorTime) + (end.offsetX || 0);
            const half = this._textWidth(end) / 2;
            return x + half >= startX && x - half <= endX;
        }

        // Lays out the optional sections of a single bar: spans of the main bar,
        // each bounded by times or by percentages of the bar's duration (a time
        // wins for the same edge, and a missing edge is the bar's own), clamped
        // to the bar as drawn. A section without its own background leaves the
        // bar's fill showing, so the node carries a null color for it. Section
        // text joins the bar's labels with its own color; icons join the icons.
        private _buildBarSections(alloc: ResourceTimelineAllocation, node: any, barX: number, barWidth: number, barTop: number, barCenterY: number, barHeight: number): void {
            const barRight = barX + barWidth;
            this._centeredSections.length = 0;
            for (const section of alloc.sections!) {
                if (!section) continue;
                const span = this._sectionSpan(alloc, section);
                if (span === null) continue;
                const x = Math.max(barX, this.getTimeToX(span.start));
                const endX = Math.min(barRight, this.getTimeToX(span.end));
                if (!(endX > x)) continue;

                const color = section.backgroundColor || null;
                const borderColor = section.borderColor || null;
                if (color || borderColor) {
                    node.sections = node._sections;
                    node._sections.push({ x, y: barTop, width: endX - x, height: barHeight, color, borderColor });
                }
                if (section.text || section.icon) {
                    this._buildSectionContent(section, node, x, endX, barCenterY, barHeight);
                }
            }
        }

        // The part of its bar a section covers, or null when that is empty.
        private _sectionSpan(alloc: ResourceTimelineAllocation, section: ResourceTimelineBarSection): ResourceTimelineTimeRange | null {
            const barStart = alloc.startTime;
            const barEnd = alloc.endTime;
            const duration = barEnd - barStart;
            const start = Math.max(barStart,
                this._sectionEdge(section.startTime, section.startPercent, barStart, duration, barStart));
            const end = Math.min(barEnd,
                this._sectionEdge(section.endTime, section.endPercent, barStart, duration, barEnd));
            return end > start ? { start, end } : null;
        }

        private _sectionEdge(time: number | null | undefined, percent: number | null | undefined, barStart: number, duration: number, fallback: number): number {
            if (typeof time === 'number' && Number.isFinite(time)) return time;
            if (typeof percent === 'number' && Number.isFinite(percent)) {
                return barStart + duration * percent / 100;
            }
            return fallback;
        }

        // Places a section's icon and text within [left, right], inset by the
        // label gap. Icons go first: one at the start or end hugs that edge and
        // narrows the room left, then text at an edge takes the next slot in from
        // it. Centered items form one group (icon before text) centered on the
        // section, moved in only as far as the room the edge items left it
        // takes. Whatever does not fit the room left is dropped - the text when
        // a centered pair is too wide - so nothing overlaps or leaves the section.
        // Under alwaysShowBarTexts the text is never dropped: an icon it has no
        // room beside gives way to it, and a text wider or taller than the
        // section is cut off at the section's edges, showing its beginning.
        private _buildSectionContent(section: ResourceTimelineBarSection, node: any, left: number, right: number, centerY: number, height: number): void {
            const metrics = this._labelMetrics();
            const gap = metrics.gap;
            let lo = left + gap;
            let hi = right - gap;

            let icon: { width: number; height: number } | null = null;
            if (section.icon) {
                const img = this._getImage(section.icon);
                // Skip until loaded, like bar icons; onload re-renders.
                if (img && img.complete && img.naturalWidth > 0) {
                    const box = Math.min(section.iconSize! > 0 ? section.iconSize! : metrics.iconSize, height);
                    const ratio = img.naturalWidth / img.naturalHeight;
                    icon = ratio >= 1
                        ? { width: box, height: box / ratio }
                        : { width: box * ratio, height: box };
                }
            }
            const always = this.config.alwaysShowBarTexts;
            const tooShort = metrics.fontSize > height;
            const text = section.text && (always || !tooShort) ? section.text : null;
            const textWidth = text ? this._labelWidth(text) : 0;
            if (always && text && icon && icon.width + gap + textWidth > hi - lo) icon = null;
            // The label gap is the first room a text that is short of it takes.
            if (always && text && textWidth > hi - lo) {
                lo = left;
                hi = right;
            }
            const cutOff = always && text !== null && textWidth > hi - lo;
            // Inside the section's border, where it has one with room within it.
            const inset = section.borderColor && right - left > 2 && height > 2 ? 1 : 0;
            const clip = text && (tooShort || cutOff) ? {
                x: left + inset, y: centerY - height / 2 + inset,
                width: right - left - 2 * inset, height: height - 2 * inset
            } : null;
            const iconPos = this._sectionPosition(section.iconPosition, 'start');
            const textPos = this._sectionPosition(section.textPosition, 'center');

            const placeIcon = (x: number) => {
                const placed = {
                    source: section.icon,
                    x, y: centerY - icon!.height / 2,
                    width: icon!.width, height: icon!.height
                };
                node.icons = node._icons;
                node._icons.push(placed);
                return placed;
            };
            const placeText = (x: number, align: string) => {
                const placed = {
                    text, x, y: centerY, align, baseline: 'middle',
                    color: section.foregroundColor || null, clip
                };
                // A cut off text is always left-aligned (see ResourceTimelineSceneLabel).
                if (clip) {
                    placed.x -= align === 'right' ? textWidth : align === 'center' ? textWidth / 2 : 0;
                    placed.align = 'left';
                }
                node.labels = node._labels;
                node._labels.push(placed);
                return placed;
            };

            if (cutOff) {
                // It takes the whole section, so the bar's center icons have no
                // side of it to go to (see _centeredTextsClear).
                // A text that opens right to left begins at the right end of that
                // part, so that end is what the section shows.
                const opening = rtlOpening(text!);
                const hidden = opening ? Math.max(0, this._labelWidth(opening) - clip!.width) : 0;
                const placed = placeText(clip!.x - hidden, 'left');
                this._centeredSections.push({ icon: null, text: placed, width: right - left, center: (left + right) / 2, lo, hi });
                return;
            }

            if (icon && iconPos !== 'center') {
                if (icon.width <= hi - lo) {
                    if (iconPos === 'end') {
                        placeIcon(hi - icon.width);
                        hi -= icon.width + gap;
                    } else {
                        placeIcon(lo);
                        lo += icon.width + gap;
                    }
                }
                icon = null;
            }
            // Text at an edge narrows the room left for the centered group just
            // as an edge icon does, so the two never overlap.
            let centerText = text;
            if (text && textPos !== 'center') {
                if (textWidth <= hi - lo) {
                    if (textPos === 'end') {
                        placeText(hi, 'right');
                        hi -= textWidth + gap;
                    } else {
                        placeText(lo, 'left');
                        lo += textWidth + gap;
                    }
                }
                centerText = null;
            }

            // The centered group is drawn whenever it fits the room the edge
            // items left, which is where it is drawn: centered on the section
            // while that keeps it clear of them, else moved in just far enough.
            // Requiring it to fit while centered on the whole section instead
            // dropped it, at the zooms where the section is only a little wider
            // than the group and its edge items, despite the room beside them.
            const centerX = (left + right) / 2;
            const fits = (width: number) => this._fitsWithin(width, lo, hi);
            // With stickyBarLabels the centered group also follows the section's
            // visible part, within the same room. One placed off the section's
            // center - always with stickyBarLabels, else when the edge items
            // moved it, or the text has to stay whatever they are (see
            // _centeredTextsClear) - is noted so the bar's center icons, placed later on the
            // same line, can move it out of their way (see
            // _avoidCenteredSections). One still on the section's center is left
            // where it has always been drawn.
            const sticky = this.config.stickyBarLabels;
            const at = (width: number) => sticky
                ? this._stickyCenter(centerX, width, lo, hi)
                : this._clampCenter(centerX, width, lo, hi);
            const note = (placedIcon: any, placedText: any, width: number, center: number) => {
                if (sticky || always || center !== centerX) {
                    this._centeredSections.push({ icon: placedIcon, text: placedText, width, center, lo, hi });
                }
            };
            if (icon && centerText && fits(icon.width + gap + textWidth)) {
                const width = icon.width + gap + textWidth;
                const center = at(width);
                const x = center - width / 2;
                note(placeIcon(x), placeText(x + icon.width + gap, 'left'), width, center);
            } else if (icon && fits(icon.width)) {
                const center = at(icon.width);
                note(placeIcon(center - icon.width / 2), null, icon.width, center);
            } else if (centerText && fits(textWidth)) {
                const center = at(textWidth);
                note(null, placeText(center, 'center'), textWidth, center);
            }
        }

        private _sectionPosition(value: string | null | undefined, fallback: string): string {
            const pos = String(value || fallback).toLowerCase();
            return pos === 'start' || pos === 'center' || pos === 'end' ? pos : fallback;
        }

        // Marquee rectangle (converting content coords back to viewport space).
        // Renderers must clip it to the content area.
        private _buildMarqueeScene(scene: any): void {
            if (!this.drag || !this.drag.moved) return;

            const c = this.config;
            const x1 = this.drag.startX - this.scrollX + c.resourceAxisWidth;
            const y1 = this.drag.startY - this.scrollY + c.timeAxisHeight;
            const x2 = this.drag.currentX - this.scrollX + c.resourceAxisWidth;
            const y2 = this.drag.currentY - this.scrollY + c.timeAxisHeight;

            const marquee = this._marqueeNode;
            marquee.x = Math.min(x1, x2);
            marquee.y = Math.min(y1, y2);
            marquee.width = Math.abs(x2 - x1);
            marquee.height = Math.abs(y2 - y1);
            scene.marquee = marquee;
        }

        // Semi-transparent preview of the allocation being edited at its proposed
        // position/size (and target row), drawn on top of the committed scene.
        // Renderers must clip it to the content area.
        private _buildGhostScene(scene: any): void {
            const ed = this.edit;
            if (!ed || !ed.moved) return;

            const c = this.config;
            const resourceY = this.getResourceToY(ed.previewResourceIndex);
            const rowH = this._rowHeight(ed.previewResourceIndex);
            const barHeight = ed.alloc.height && ed.alloc.height > 0 ? ed.alloc.height : c.barHeight;
            let centerY: number;
            if (ed.mode === 'create' || ed.previewResourceIndex !== ed.origResourceIndex) {
                // It has no lane on this row yet, so it follows the pointer, as far
                // from the edges of the row as a row of a single bar keeps it.
                const pad = Math.min(Math.max(c.resourceHeight, barHeight), rowH) / 2;
                const pointerY = ed.pointerY === undefined ? rowH / 2 : ed.pointerY - this._rowContentTop(ed.previewResourceIndex);
                centerY = resourceY + Math.max(pad, Math.min(pointerY, rowH - pad));
            } else {
                // The ghost keeps the bar's committed stack lane; lanes recompute on commit.
                centerY = resourceY + rowH / 2 + this._stackOffset(ed.alloc);
            }
            const barTop = centerY - barHeight / 2;
            const x1 = this.getTimeToX(ed.previewStart);
            const x2 = this.getTimeToX(ed.previewEnd);

            const ghost = this._ghostNode;
            ghost.x = x1;
            ghost.y = barTop;
            ghost.width = Math.max(c.minBarWidth, x2 - x1);
            ghost.height = barHeight;
            ghost.color = ed.alloc.color || c.colors.barSelected;
            // Time readout above the ghost for precise feedback while dragging -
            // below it where the row sits so close to the time axis that the
            // readout would be cut off by the clip of the content area.
            ghost.label = this._text('timeRangeFormat',
                this._time.formatDateTime(ed.previewStart), this._time.formatDateTime(ed.previewEnd));
            ghost.labelBelow = barTop - 2 - this._labelMetrics().lineHeight < c.timeAxisHeight;
            scene.ghost = ghost;
        }

        // ---- Zone-aware date/time ----
        //
        // All wall-clock arithmetic lives in ResourceTimelineZonedTime
        // (BitResourceTimelineZonedTime.ts); the engine only holds the instance
        // and rebuilds it when the zone or locale option changes.

        private _rebuildDateFormatters(): void {
            this._time = new ResourceTimelineZonedTime(this.config.timeZone, this.config.locale);
        }

        // Returns a cached <img> for the given source, creating and loading it on
        // first use. A completed load schedules a re-render so the icon appears as
        // soon as it is ready.
        private _getImage(src: string): HTMLImageElement {
            let img = this.imageCache.get(src);
            if (img) {
                // Refresh recency: Map preserves insertion order, so re-inserting
                // moves this entry to the newest position for the eviction below.
                this.imageCache.delete(src);
                this.imageCache.set(src, img);
                return img;
            }

            img = new Image();
            this.imageCache.set(src, img);
            img.onload = () => {
                if (this._disposed) return;
                if (this._hasTimeRange()) this.render();
            };
            // On error the image stays incomplete (naturalWidth === 0) and is
            // simply skipped when laying out.
            img.onerror = () => { };
            img.src = src;

            // Evict least-recently-used entries once over the cap.
            while (this.imageCache.size > MAX_IMAGE_CACHE) {
                const oldest = this.imageCache.keys().next().value as string;
                const evicted = this.imageCache.get(oldest);
                if (evicted) { evicted.onload = null; evicted.onerror = null; }
                this.imageCache.delete(oldest);
            }
            return img;
        }

        // ---- Pointer interaction: click, Ctrl/Cmd-click, and marquee drag ----

        // Converts a viewport pointer event to surface-local coordinates, through
        // the cached surface rect (see _surfaceRect: reading it per event would
        // force a synchronous layout on every pointermove).
        private _eventToCanvas(e: MouseEvent): { x: number; y: number } {
            let rect = this._surfaceRect;
            if (!rect) {
                rect = this._surfaceRect = this.renderer!.surface.getBoundingClientRect();
            }
            return { x: e.clientX - rect.left, y: e.clientY - rect.top };
        }

        // True when the point lies within the scrollable content area (i.e. not on
        // either sticky axis).
        private _isInContentArea(canvasX: number, canvasY: number): boolean {
            return canvasX >= this.config.resourceAxisWidth && canvasY >= this.config.timeAxisHeight;
        }

        // Converts surface-local coordinates into scroll-independent content
        // coordinates so an in-progress marquee tracks the data while scrolling.
        private _canvasToContent(canvasX: number, canvasY: number): { x: number; y: number } {
            return {
                x: canvasX - this.config.resourceAxisWidth + this.scrollX,
                y: canvasY - this.config.timeAxisHeight + this.scrollY
            };
        }

        public handlePointerDown(e: PointerEvent): void {
            // Every gesture starts from a fresh rect (see _surfaceRect): the page
            // can move the surface without resizing or scrolling anything - an
            // OnSelectionChanged handler rendering a strip above the timeline -
            // while the pointer never leaves it, and a press mapped through the
            // old rect would hit the bar of another row. One read per press is
            // cheap; it is pointermove that the cache is for.
            this._surfaceRect = null;

            // A disabled timeline is view-only: a press selects, drags, edits and
            // reports nothing. Nothing is prevented either, so the browser's own
            // focus handling and touch panning take the press as they would.
            if (this.config.disabled) return;

            // Most presses below preventDefault (to stop a native text/image
            // selection from starting under a marquee or edit drag), and that also
            // suppresses the browser's own focus handling - a canceled pointerdown
            // never produces the mousedown that would focus the wrapper. Without
            // this the timeline could only be focused with Tab, so every keyboard
            // shortcut looked dead after clicking it. preventScroll because the
            // wrapper *is* the scroll container: focusing it normally would scroll
            // the press out from under the pointer.
            this.wrapper.focus({ preventScroll: true });

            // Touch is reserved for native panning of the wrapper. Remember the
            // press so a quick, stationary touch can be treated as a tap-to-select
            // on release; do not capture or preventDefault so scrolling still works.
            if (e.pointerType === 'touch') {
                const { x, y } = this._eventToCanvas(e);
                this._touch = { x, y, additive: this._isAdditiveEvent(e), range: e.shiftKey };
                this._press = { pointerId: e.pointerId, x, y };
                this._suppressClick = false;
                return;
            }

            // Mouse/pen: only react to the primary (left) button.
            if (e.button !== 0) return;

            // Any press ends a hover: hide the tooltip so it doesn't linger over a
            // drag/edit or a fresh selection.
            this._hideTooltip();

            const { x: canvasX, y: canvasY } = this._eventToCanvas(e);
            this._press = { pointerId: e.pointerId, x: canvasX, y: canvasY };
            this._suppressClick = false;

            // Presses on the sticky axes clear the selection (unless modified). A
            // press on a group row in the resource axis toggles its collapsed state.
            if (!this._isInContentArea(canvasX, canvasY)) {
                if (canvasX < this.config.resourceAxisWidth && canvasY >= this.config.timeAxisHeight) {
                    const rowIndex = this._rowAtY(canvasY);
                    if (rowIndex >= 0 && this._rows[rowIndex].hasChildren) {
                        this._toggleGroup(this._rows[rowIndex].resource.id);
                        return;
                    }
                }
                if (!this._isAdditiveEvent(e)) {
                    this._clearSelectionInternal();
                }
                return;
            }

            // Editing: a press that lands on an unlocked bar begins a move/resize
            // instead of a marquee. Locked bars (and misses) fall through to marquee
            // / click-select below, unless EmptyDragAction is Create. While another
            // edit waits for the host, a press on a bar begins none (it would take
            // that edit's unconfirmed preview as where the bars were, see
            // _keyboardEdit) and only selects.
            if (this.config.editable) {
                const hit = this._barAt(canvasX, canvasY);
                const zone = hit && this._editZone(hit.alloc, canvasX);
                if (zone && !this._editPending) {
                    try { this.renderer!.surface.setPointerCapture(e.pointerId); } catch { /* ignore */ }
                    e.preventDefault();
                    const content = this._canvasToContent(canvasX, canvasY);
                    this.edit = {
                        pointerId: e.pointerId,
                        mode: zone,
                        alloc: hit.alloc,
                        additive: this._isAdditiveEvent(e),
                        range: e.shiftKey,
                        origStart: hit.alloc.startTime,
                        origEnd: hit.alloc.endTime,
                        origResourceId: hit.alloc.resourceId,
                        origResourceIndex: hit.resourceIndex,
                        grabX: content.x,
                        previewStart: hit.alloc.startTime,
                        previewEnd: hit.alloc.endTime,
                        previewResourceIndex: hit.resourceIndex,
                        moved: false,
                        companions: this._companionEdits(hit.alloc)
                    };
                    return;
                }
                if (!zone && !this._isAdditiveEvent(e) && this._isCreateEmptyDrag()) {
                    const rowIndex = this.getYToResource(canvasY);
                    if (rowIndex >= 0) {
                        try { this.renderer!.surface.setPointerCapture(e.pointerId); } catch { /* ignore */ }
                        e.preventDefault();
                        const content = this._canvasToContent(canvasX, canvasY);
                        const start = this._snapTime(this.getXToTime(canvasX));
                        const minDuration = Math.max(1, Math.round((this.config.editMinDurationMinutes || 0) * 60000));
                        const end = start + minDuration;
                        const resourceId = this._rows[rowIndex].resource.id;
                        this.edit = {
                            pointerId: e.pointerId,
                            mode: 'create',
                            // A bar to be: it has no id until the host creates it
                            // (see _commitCreate).
                            alloc: { resourceId, startTime: start, endTime: end } as ResourceTimelineAllocation,
                            additive: false,
                            origStart: start,
                            origEnd: end,
                            origResourceId: resourceId,
                            origResourceIndex: rowIndex,
                            grabX: content.x,
                            previewStart: start,
                            previewEnd: end,
                            previewResourceIndex: rowIndex,
                            moved: false
                        };
                        return;
                    }
                }
            }

            // Route this pointer's subsequent move/up to the surface even if it
            // leaves, and prevent the press from starting a native text/image
            // selection while dragging the marquee.
            try { this.renderer!.surface.setPointerCapture(e.pointerId); } catch { /* ignore */ }
            e.preventDefault();

            const content = this._canvasToContent(canvasX, canvasY);
            this.drag = {
                pointerId: e.pointerId,
                additive: this._isAdditiveEvent(e),
                range: e.shiftKey,
                startX: content.x,
                startY: content.y,
                currentX: content.x,
                currentY: content.y,
                // Snapshot of the selection at drag start, used as the base set
                // when the drag is additive (Ctrl/Cmd held).
                baseSelection: new Set(this.selectedBars),
                moved: false
            };
        }

        // Right-click (or long-press, where the browser maps it to contextmenu):
        // the native browser menu is always suppressed - it would cover the
        // timeline - and the hit under the pointer is reported to .NET so the host
        // can show its own menu. Reports the bar (when one is hit), the resource
        // row and the time under the pointer; on the resource axis only the row.
        // Clicks on the time axis or the corner report nothing. A disabled
        // timeline reports nothing either, and leaves the browser its own menu.
        public handleContextMenu(e: MouseEvent): void {
            if (this.config.disabled) return;
            e.preventDefault();
            this._hideTooltip();

            const { x, y } = this._eventToCanvas(e);
            const hit = this._pointerHit(x, y);
            if (hit.area === 'timeAxis' || hit.area === 'corner') return;
            if (hit.area === 'resourceAxis' && !hit.resourceId) return;

            this._notifyPointer('OnTimelineContextMenu', e, hit);
        }

        // Classifies a surface point as content, resource axis, time axis or corner.
        private _hitArea(canvasX: number, canvasY: number): string {
            const c = this.config;
            if (canvasX < c.resourceAxisWidth && canvasY < c.timeAxisHeight) return 'corner';
            if (canvasY < c.timeAxisHeight) return 'timeAxis';
            if (canvasX < c.resourceAxisWidth) return 'resourceAxis';
            return 'content';
        }

        // Resolves what a surface point sits on: hit area, bar (or overflow
        // cluster), resource row and time. Shared by click, double-click and
        // context-menu so those events agree with selection hit-testing.
        private _pointerHit(canvasX: number, canvasY: number): ResourceTimelinePointerHit {
            const area = this._hitArea(canvasX, canvasY);
            let allocId = null;
            let overflowIds = null;
            let resourceId = null;
            let time = null;

            if (area === 'content') {
                const rowIndex = this.getYToResource(canvasY);
                if (rowIndex !== -1) resourceId = this._rows[rowIndex].resource.id;
                if (this._hasTimeRange()) time = Math.round(this.getXToTime(canvasX));
                const overflow = this._overflowAt(canvasX, canvasY);
                if (overflow) {
                    overflowIds = overflow.ids;
                } else {
                    const hit = this._barAt(canvasX, canvasY);
                    if (hit) allocId = hit.alloc.id;
                }
            } else if (area === 'resourceAxis') {
                const rowIndex = this._rowAtY(canvasY);
                if (rowIndex >= 0) resourceId = this._rows[rowIndex].resource.id;
            } else if (area === 'timeAxis') {
                if (this._hasTimeRange()) time = Math.round(this.getXToTime(canvasX));
            }

            return { area, allocId, overflowIds, resourceId, time, x: canvasX, y: canvasY };
        }

        // Raises OnClick (and OnDoubleClick on the second still press) after a
        // press that never became a drag, edit or pan. Native click/dblclick are
        // not used: pointerdown preventDefault on content gestures suppresses them.
        private _maybeEmitClick(e: PointerEvent): void {
            const press = this._press;
            this._press = null;
            if (!press || this._suppressClick) {
                this._suppressClick = false;
                return;
            }
            const { x, y } = this._eventToCanvas(e);
            if (Math.abs(x - press.x) > this.config.dragThreshold ||
                Math.abs(y - press.y) > this.config.dragThreshold) {
                return;
            }
            const hit = this._pointerHit(x, y);
            this._notifyPointer('OnTimelineClick', e, hit);
            if (this._recordClick(x, y)) {
                this._notifyPointer('OnTimelineDoubleClick', e, hit);
            }
        }

        // True when this still press is the even click of a double-click pair
        // (2nd, 4th, ...) within DBLCLICK_MS and dragThreshold of the previous.
        private _recordClick(x: number, y: number, now?: number | null): boolean {
            const t = now != null ? now : (typeof performance !== 'undefined' ? performance.now() : Date.now());
            const last = this._lastClick;
            const threshold = this.config.dragThreshold ?? 4;
            const within = last
                && (t - last.t) <= DBLCLICK_MS
                && Math.abs(x - last.x) <= threshold
                && Math.abs(y - last.y) <= threshold;
            const count = within ? last.count + 1 : 1;
            this._lastClick = { t, x, y, count };
            return count > 1 && count % 2 === 0;
        }

        private _notifyPointer(method: string, e: MouseEvent, hit: ResourceTimelinePointerHit): void {
            if (!this.dotNetRef) return;
            this.dotNetRef.invokeMethodAsync(
                method,
                hit.allocId,
                hit.overflowIds,
                hit.resourceId,
                hit.time,
                hit.area,
                hit.x,
                hit.y,
                e.clientX,
                e.clientY,
                !!e.ctrlKey,
                !!e.shiftKey,
                !!e.metaKey,
                !!e.altKey)
                .catch((error) => console.error(
                    `BitResourceTimeline ${method} callback failed:`, error));
        }

        public handlePointerMove(e: PointerEvent): void {
            // Disabled: no gesture is in progress (switching it on canceled any),
            // and a hover shows no tooltip and reports no bar.
            if (this.config.disabled) return;

            // Touch: a movement beyond the threshold means the user is panning, not
            // tapping, so cancel pending tap-to-select.
            if (e.pointerType === 'touch') {
                if (this._touch) {
                    const { x, y } = this._eventToCanvas(e);
                    if (Math.abs(x - this._touch.x) > this.config.dragThreshold ||
                        Math.abs(y - this._touch.y) > this.config.dragThreshold) {
                        this._touch = null;
                        this._suppressClick = true;
                    }
                }
                return;
            }

            // An in-progress edit takes precedence over marquee handling: update the
            // previewed position/size and repaint the ghost.
            if (this.edit && e.pointerId === this.edit.pointerId) {
                const { x: cx, y: cy } = this._eventToCanvas(e);
                const content = this._canvasToContent(cx, cy);
                this._applyEditPreview(content, cy);
                this.render();
                return;
            }

            if (!this.drag || e.pointerId !== this.drag.pointerId) {
                // Not dragging: update the edit cursor (when editable) and the
                // hover tooltip (when enabled) for the bar under the pointer.
                this._onHoverMove(e);
                return;
            }

            const { x: canvasX, y: canvasY } = this._eventToCanvas(e);
            const content = this._canvasToContent(canvasX, canvasY);
            this.drag.currentX = content.x;
            this.drag.currentY = content.y;

            const dx = Math.abs(content.x - this.drag.startX);
            const dy = Math.abs(content.y - this.drag.startY);
            if (!this.drag.moved && (dx > this.config.dragThreshold || dy > this.config.dragThreshold)) {
                this.drag.moved = true;
            }

            if (this.drag.moved) {
                // Recomputing the selection scans every row the marquee covers, so
                // it is deferred to the paint frame rather than run per pointermove
                // (which fires several times per frame on a high-rate pointer).
                this._marqueeDirty = true;
                this.render();
            }
        }

        public handlePointerUp(e: PointerEvent): void {
            // Disabled: no tap, click or double-click selects or reports anything.
            if (this.config.disabled) return;

            // Touch: complete a tap-to-select if the touch stayed put.
            if (e.pointerType === 'touch') {
                if (this._touch) {
                    const { x, y } = this._eventToCanvas(e);
                    const moved = Math.abs(x - this._touch.x) > this.config.dragThreshold ||
                        Math.abs(y - this._touch.y) > this.config.dragThreshold;
                    if (!moved) {
                        if (this._isInContentArea(x, y)) {
                            this._handleClickSelect(x, y, this._touch.additive, this._touch.range);
                        } else if (x < this.config.resourceAxisWidth && y >= this.config.timeAxisHeight) {
                            // Tap on a group row toggles it; otherwise clear.
                            const rowIndex = this._rowAtY(y);
                            if (rowIndex >= 0 && this._rows[rowIndex].hasChildren) {
                                this._toggleGroup(this._rows[rowIndex].resource.id);
                            } else if (!this._touch.additive) {
                                this._clearSelectionInternal();
                            }
                        } else if (!this._touch.additive) {
                            this._clearSelectionInternal();
                        }
                    } else {
                        this._suppressClick = true;
                    }
                    this._touch = null;
                }
                this._maybeEmitClick(e);
                return;
            }

            // Finish an in-progress edit: commit if it actually moved/resized,
            // otherwise treat the press as a plain click (select the bar).
            if (this.edit && e.pointerId === this.edit.pointerId) {
                try { this.renderer!.surface.releasePointerCapture(e.pointerId); } catch { /* ignore */ }
                const ed = this.edit;
                this.edit = null;
                if (ed.moved) {
                    this._suppressClick = true;
                    this._commitEdit(ed).catch((error) =>
                        console.error('BitResourceTimeline edit commit failed:', error));
                } else {
                    const { x, y } = this._eventToCanvas(e);
                    this._handleClickSelect(x, y, ed.additive, ed.range);
                }
                this._maybeEmitClick(e);
                return;
            }

            if (!this.drag || e.pointerId !== this.drag.pointerId) {
                this._maybeEmitClick(e);
                return;
            }

            try { this.renderer!.surface.releasePointerCapture(e.pointerId); } catch { /* ignore */ }
            const drag = this.drag;
            this.drag = null;
            this._marqueeDirty = false;

            if (drag.moved) {
                this._suppressClick = true;
                // Finalize synchronously against the drag's final rectangle: the
                // notification below must carry the selection for where the marquee
                // ended, not for the last frame that happened to paint. Compare
                // against the snapshot taken at pointer-down: paint frames already
                // wrote selectedBars, so a before/after at this point would miss
                // a real change.
                this._applyMarqueeSelection(drag);
                this.render();
                if (!this._selectionEquals(drag.baseSelection, this.selectedBars)) {
                    this._notifySelection();
                }
            } else {
                // No meaningful movement: treat as a click / Ctrl-click.
                const { x: canvasX, y: canvasY } = this._eventToCanvas(e);
                this._handleClickSelect(canvasX, canvasY, drag.additive, drag.range);
            }
            this._maybeEmitClick(e);
        }

        // Aborts an in-progress interaction (e.g. the browser takes the pointer over
        // for scrolling, or the gesture is otherwise interrupted).
        public handlePointerCancel(e: PointerEvent): void {
            this._touch = null;
            this._press = null;
            this._suppressClick = false;
            if (this.edit && e.pointerId === this.edit.pointerId) {
                try { this.renderer!.surface.releasePointerCapture(e.pointerId); } catch { /* ignore */ }
                // Discard the preview; the allocation keeps its original position.
                this.edit = null;
                this.render();
                return;
            }
            if (this.drag && e.pointerId === this.drag.pointerId) {
                try { this.renderer!.surface.releasePointerCapture(e.pointerId); } catch { /* ignore */ }
                this.drag = null;
                this._marqueeDirty = false;
                this.render();
            }
        }

        // Ctrl/Cmd + wheel zooms around the cursor; a plain wheel is left to the
        // browser for normal scrolling.
        public handleWheel(e: WheelEvent): void {
            if (!(e.ctrlKey || e.metaKey) || !this._hasTimeRange()) return;
            e.preventDefault();
            const { x } = this._eventToCanvas(e);
            // Zoom in when the wheel moves up (negative deltaY).
            const factor = e.deltaY < 0 ? 1.1 : 1 / 1.1;
            this.zoomBy(factor, x);
        }

        // ---- Keyboard interaction (accessibility) ----
        //
        // Arrow Left/Right move a roving focus between allocations in the current
        // resource row. Up/Down move to the nearest allocation in the adjacent
        // row; Home/End jump to the first/last in the row. Enter selects the
        // focused bar (Ctrl/Cmd+Enter or Space toggles it into a multi-selection),
        // Escape clears the selection. PageUp/PageDown pan the time axis by a
        // viewport, and Ctrl/Cmd +/-/0 zoom. When editing is enabled, Alt+Left/
        // Right move the focused bar, Alt+Up/Down change its resource, Alt+Shift+
        // Left/Right resize the end edge and Alt+Shift+Up/Down resize the start
        // edge. The focused bar is scrolled into view and announced through the
        // live region so screen-reader users can follow along. Day/week panning
        // is left to the host via panByDays. A disabled timeline only pages and
        // zooms.
        //
        // Escape acts only while there is a selection to clear (and the timeline
        // is not disabled); the wrapper's data-bit-esc claim says exactly that to
        // the library's Escape coordination (see _syncEscapeClaim).
        public handleKeyDown(e: KeyboardEvent): void {
            // A key pressed during an IME composition is the composition's.
            if (BitBlazorUI.Utils.isComposingKey(e)) return;
            if (!this._hasTimeRange()) return;
            const mod = e.ctrlKey || e.metaKey;
            const key = e.key;

            if (mod && (key === '+' || key === '=')) { e.preventDefault(); this.zoomIn(); return; }
            if (mod && (key === '-' || key === '_')) { e.preventDefault(); this.zoomOut(); return; }
            if (mod && key === '0') { e.preventDefault(); this.resetZoom(); return; }

            if (this.config.disabled) {
                if (key === 'PageUp') { e.preventDefault(); this._pageScroll(-1); }
                else if (key === 'PageDown') { e.preventDefault(); this._pageScroll(1); }
                return;
            }

            if (mod && (key === 'c' || key === 'C') && this.config.editable) {
                e.preventDefault();
                this._copySelection();
                return;
            }
            if (mod && (key === 'v' || key === 'V') && this.config.editable) {
                e.preventDefault();
                this._pasteClipboard();
                return;
            }
            if (this.config.editable && this.config.allowDelete
                && (key === 'Delete' || key === 'Backspace')) {
                e.preventDefault();
                this._deleteSelection();
                return;
            }

            // Editing (Alt held): move/resize the focused bar by one snap step.
            //   Alt+Left/Right       move earlier/later in time
            //   Alt+Shift+Left/Right shrink/grow the end edge (resize)
            //   Alt+Up/Down          move to the previous/next resource row
            if (e.altKey && this.config.editable && this._focusAlloc) {
                const isEditKey = key === 'ArrowLeft' || key === 'ArrowRight'
                    || key === 'ArrowUp' || key === 'ArrowDown';
                if (isEditKey && this._focusAlloc.locked) {
                    e.preventDefault();
                    this._announce(this._text('barLocked'));
                    return;
                }
                switch (key) {
                    case 'ArrowLeft':
                        e.preventDefault();
                        this._keyboardEdit(e.shiftKey ? 'resize-end' : 'move-time', -1);
                        return;
                    case 'ArrowRight':
                        e.preventDefault();
                        this._keyboardEdit(e.shiftKey ? 'resize-end' : 'move-time', 1);
                        return;
                    case 'ArrowUp':
                        e.preventDefault();
                        // Shift resizes the start edge (grow earlier); otherwise
                        // move to the previous resource row.
                        if (e.shiftKey) this._keyboardEdit('resize-start', -1);
                        else if (this.config.allowResourceChange) this._keyboardEdit('move-resource', -1);
                        return;
                    case 'ArrowDown':
                        e.preventDefault();
                        // Shift resizes the start edge (shrink later); otherwise
                        // move to the next resource row.
                        if (e.shiftKey) this._keyboardEdit('resize-start', 1);
                        else if (this.config.allowResourceChange) this._keyboardEdit('move-resource', 1);
                        return;
                    default: break;
                }
            }

            switch (key) {
                case 'ArrowLeft':
                    e.preventDefault();
                    this._moveFocusHorizontal(-1);
                    break;
                case 'ArrowRight':
                    e.preventDefault();
                    this._moveFocusHorizontal(1);
                    break;
                case 'ArrowUp': e.preventDefault(); this._moveFocusVertical(-1); break;
                case 'ArrowDown': e.preventDefault(); this._moveFocusVertical(1); break;
                case 'Home': e.preventDefault(); this._moveFocusToEdge(-1); break;
                case 'End': e.preventDefault(); this._moveFocusToEdge(1); break;
                case 'PageUp': e.preventDefault(); this._pageScroll(-1); break;
                case 'PageDown': e.preventDefault(); this._pageScroll(1); break;
                case 'Enter': e.preventDefault(); this._toggleSelectFocused(mod); break;
                case ' ':
                case 'Spacebar': e.preventDefault(); this._toggleSelectFocused(true); break;
                case 'Escape':
                    if (this.selectedBars.size) {
                        e.preventDefault();
                        this._clearSelectionInternal();
                        this._announce(this._text('selectionCleared'));
                    }
                    break;
                default: break;
            }
        }

        // First on-screen resource row, used to seed the keyboard focus when the
        // user starts navigating without a prior focus.
        private _firstVisibleResourceIndex(): number {
            const idx = this._rowIndexAtContentY(this.scrollY);
            const base = idx < 0 ? 0 : idx;
            return Math.max(0, Math.min(this._rows.length - 1, base));
        }

        // Allocation whose start time is closest to the given time (binary search
        // over the startTime-sorted row), used to keep the column roughly stable
        // when moving between rows.
        private _nearestAllocByTime(list: ResourceTimelineAllocation[], time: number): ResourceTimelineAllocation {
            let lo = 0, hi = list.length;
            while (lo < hi) {
                const mid = (lo + hi) >> 1;
                if (list[mid].startTime < time) lo = mid + 1; else hi = mid;
            }
            if (lo <= 0) return list[0];
            if (lo >= list.length) return list[list.length - 1];
            const before = list[lo - 1], after = list[lo];
            return (time - before.startTime) <= (after.startTime - time) ? before : after;
        }

        private _moveFocusHorizontal(dir: number): void {
            if (!this._rows.length) return;
            if (this._focusResource < 0) this._focusResource = this._firstVisibleResourceIndex();
            const list = this._rowIndexFor(this._rows[this._focusResource].resource.id).items;
            if (!list.length) { this._focusAlloc = null; this._announceFocus(); return; }

            let idx;
            if (!this._focusAlloc) {
                idx = dir > 0 ? 0 : list.length - 1;
            } else {
                const cur = list.indexOf(this._focusAlloc);
                idx = cur < 0 ? (dir > 0 ? 0 : list.length - 1) : cur + dir;
            }
            idx = Math.max(0, Math.min(list.length - 1, idx));
            this._focusAlloc = list[idx];
            this._scrollFocusIntoView();
            this._announceFocus();
            this.render();
        }

        private _moveFocusVertical(dir: number): void {
            if (!this._rows.length) return;
            if (this._focusResource < 0) {
                this._focusResource = this._firstVisibleResourceIndex();
            } else {
                this._focusResource = Math.max(0, Math.min(this._rows.length - 1, this._focusResource + dir));
            }
            const list = this._rowIndexFor(this._rows[this._focusResource].resource.id).items;
            if (!list.length) {
                this._focusAlloc = null;
            } else {
                const anchorTime = this._focusAlloc
                    ? this._focusAlloc.startTime
                    : this.getXToTime(this.config.resourceAxisWidth + this._visibleWidth / 2);
                this._focusAlloc = this._nearestAllocByTime(list, anchorTime);
            }
            this._scrollFocusIntoView();
            this._announceFocus();
            this.render();
        }

        private _moveFocusToEdge(dir: number): void {
            if (!this._rows.length) return;
            if (this._focusResource < 0) this._focusResource = this._firstVisibleResourceIndex();
            const list = this._rowIndexFor(this._rows[this._focusResource].resource.id).items;
            if (list.length) this._focusAlloc = dir < 0 ? list[0] : list[list.length - 1];
            this._scrollFocusIntoView();
            this._announceFocus();
            this.render();
        }

        // Pans the time axis by ~90% of a viewport width (keyboard paging).
        private _pageScroll(dir: number): void {
            const step = this._visibleWidth * 0.9;
            const target = Math.max(0, Math.min(this.scrollX + dir * step, this._virtualScrollMaxX));
            if (target !== this.scrollX) {
                this._setVirtualScrollX(target);
                this.render();
            }
        }

        // Instant the day-start step is measured from. After a midnight landing,
        // native scrollLeft snaps to a CSS pixel, so the lead can sit a fraction
        // of a pixel before that midnight. That must still count as the midnight
        // just landed on; otherwise the next step is a same-day realign (or a
        // skipped day going back) instead of a calendar step.
        private _leadDayStartOrigin(lead: number): number {
            const nextStart = this._time.nextDay(this._time.startOfDay(lead));
            const snapMs = (1 + 0.5 * Math.max(this._scrollScaleX, 1)) / this._pixelsPerMs;
            return nextStart - lead > 0 && nextStart - lead <= snapMs ? nextStart : lead;
        }

        // Pans the time axis by whole days (negative moves back). By default a
        // step is exactly 24 hours, keeping the same time of day at the left
        // edge. With panToDayStart, the left edge lands on a local midnight: the
        // start of the day `days` calendar days away in the configured zone, so
        // a DST 23/25-hour day is one step. A boolean second argument overrides
        // the config for this call (`null`/`undefined` keeps the option). Clamped
        // to the timeline's range, so a press at either end is a no-op. Returns
        // whether the view moved.
        public panByDays(days: number, panToDayStart?: boolean | null): boolean {
            if (!this._hasTimeRange() || !(this._pixelsPerHour > 0) || !days) return false;

            const toDayStart = panToDayStart ?? this.config.panToDayStart;
            let target;
            if (toDayStart) {
                const lead = this.getXToTime(this.config.resourceAxisWidth);
                const targetTime = this._time.addDays(this._leadDayStartOrigin(lead), days);
                target = (targetTime - this.timeRange.start!) * this._pixelsPerMs;
            } else {
                target = this.scrollX + days * 24 * this._pixelsPerHour;
            }
            target = Math.max(0, Math.min(target, this._virtualScrollMaxX));
            if (target === this.scrollX) return false;

            this._setVirtualScrollX(target);
            this.render();
            this._announceVisibleRange();
            return true;
        }

        // Announces where the view has landed after a pan. The bar focus has not
        // moved, so the time at the leading edge is what changed and what a
        // screen-reader user needs to hear. Formatting is skipped outright when
        // there is no live region to hear it.
        private _announceVisibleRange(): void {
            if (!this._liveRegion) return;
            this._announce(this._time.formatDateTime(this.getXToTime(this.config.resourceAxisWidth)));
        }

        // Selects the focused bar. additive toggles it within a multi-selection;
        // otherwise it replaces the selection with just this bar.
        private _toggleSelectFocused(additive: boolean): void {
            if (!this._focusAlloc) return;
            const previous = new Set(this.selectedBars);
            if (additive) {
                if (this.selectedBars.has(this._focusAlloc.id)) {
                    this.selectedBars.delete(this._focusAlloc.id);
                } else {
                    this.selectedBars.add(this._focusAlloc.id);
                }
            } else {
                this.selectedBars.clear();
                this.selectedBars.add(this._focusAlloc.id);
            }
            this._commitSelectionIfChanged(previous);
            this._announceFocus();
        }

        // Scrolls the viewport (both axes) so the focused row and bar are visible,
        // syncing scrollX/scrollY so the immediate render is correct rather than
        // waiting for the async scroll event.
        private _scrollFocusIntoView(): void {
            const c = this.config;
            if (this._focusResource >= 0) {
                let sy = this._rowScrollY(this._focusResource, this._focusAlloc);
                const maxScrollTop = Math.max(0, this.wrapper.scrollHeight - this.wrapper.clientHeight);
                sy = Math.max(0, Math.min(sy, maxScrollTop));
                if (sy !== this.scrollY) { this.wrapper.scrollTop = sy; this.scrollY = sy; }
            }

            if (this._focusAlloc) {
                const margin = 24;
                const startC = this._timeToContentX(this._effectiveStartTime(this._focusAlloc));
                const endC = Math.max(startC + c.minBarWidth, this._timeToContentX(this._effectiveEndTime(this._focusAlloc)));
                const viewLeft = this.scrollX;
                const viewRight = viewLeft + this._visibleWidth;
                let sx = this.scrollX;
                if (startC < viewLeft) sx = startC - margin;
                else if (endC > viewRight) sx = endC - this._visibleWidth + margin;
                sx = Math.max(0, Math.min(sx, this._virtualScrollMaxX));
                if (sx !== this.scrollX) this._setVirtualScrollX(sx);
            }
        }

        // Announces the current keyboard focus (resource, bar time range, and
        // whether it is selected) to the live region.
        private _announceFocus(): void {
            if (this._focusResource < 0 || this._focusResource >= this._rows.length) return;
            const resource = this._rows[this._focusResource].resource;
            if (!this._focusAlloc) {
                this._announce(this._text('emptyRowFormat', resource.name));
                return;
            }
            const a = this._focusAlloc;
            const start = this._time.formatDateTime(a.startTime);
            const end = this._time.formatDateTime(a.endTime);
            const label = barTextLabel(a);
            const focused = label
                ? this._text('focusedLabeledBarFormat', resource.name, label, start, end)
                : this._text('focusedBarFormat', resource.name, start, end);
            this._announce(this.selectedBars.has(a.id) ? this._text('selectedBarFormat', focused) : focused);
        }

        // Selects (or toggles) the bar under the click, or a Shift-click range.
        private _handleClickSelect(canvasX: number, canvasY: number, additive: boolean, range?: boolean): void {
            if (!this._isInContentArea(canvasX, canvasY)) return;

            const previous = new Set(this.selectedBars);

            const overflow = this._overflowAt(canvasX, canvasY);
            if (overflow) {
                if (additive) {
                    for (const id of overflow.ids) this.selectedBars.add(id);
                } else {
                    this.selectedBars.clear();
                    for (const id of overflow.ids) this.selectedBars.add(id);
                }
                this._selectionAnchorId = overflow.ids[0] || this._selectionAnchorId;
                this._commitSelectionIfChanged(previous);
                return;
            }

            const hit = this._barAt(canvasX, canvasY);
            const clickedBar = hit ? hit.alloc : null;

            if (additive) {
                if (clickedBar) {
                    if (this.selectedBars.has(clickedBar.id)) {
                        this.selectedBars.delete(clickedBar.id);
                    } else {
                        this.selectedBars.add(clickedBar.id);
                    }
                    this._selectionAnchorId = clickedBar.id;
                }
            } else if (range && clickedBar) {
                const fromId = this._selectionAnchorId
                    || (this._focusAlloc && this._focusAlloc.id)
                    || clickedBar.id;
                this._selectRange(fromId, clickedBar.id);
            } else {
                this.selectedBars.clear();
                if (clickedBar) {
                    this.selectedBars.add(clickedBar.id);
                    this._selectionAnchorId = clickedBar.id;
                }
            }

            this._commitSelectionIfChanged(previous);
        }

        private _overflowAt(canvasX: number, canvasY: number): ResourceTimelineOverflowHit | null {
            const hits = this._overflowHits || [];
            for (let i = 0; i < hits.length; i++) {
                const h = hits[i];
                if (canvasX >= h.x && canvasX <= h.x + h.width
                    && canvasY >= h.y && canvasY <= h.y + h.height) {
                    return h;
                }
            }
            return null;
        }

        private _selectRange(fromId: string, toId: string): void {
            const order = [];
            for (let r = 0; r < this._rows.length; r++) {
                const items = this._rowIndexFor(this._rows[r].resource.id).items;
                for (let i = 0; i < items.length; i++) {
                    if (!this._isOverflow(items[i])) order.push(items[i]);
                }
            }
            let i1 = -1, i2 = -1;
            for (let i = 0; i < order.length; i++) {
                if (order[i].id === fromId) i1 = i;
                if (order[i].id === toId) i2 = i;
            }
            if (i2 < 0) return;
            if (i1 < 0) i1 = i2;
            const lo = Math.min(i1, i2), hi = Math.max(i1, i2);
            this.selectedBars.clear();
            for (let i = lo; i <= hi; i++) this.selectedBars.add(order[i].id);
        }

        private _isOverflow(alloc: ResourceTimelineAllocation): boolean {
            const info = this._laneInfo.get(alloc);
            return !!(info && info.overflow);
        }

        // Bar vertical band in content-space Y (row-top origin), for marquee.
        private _barContentBand(alloc: ResourceTimelineAllocation, resourceIndex: number): { top: number; bottom: number } {
            const rowTop = this._rowContentTop(resourceIndex);
            const rowH = this._rowHeight(resourceIndex);
            const barHeight = alloc.height && alloc.height > 0 ? alloc.height : this.config.barHeight;
            const center = rowTop + rowH / 2 + this._stackOffset(alloc);
            return { top: center - barHeight / 2, bottom: center + barHeight / 2 };
        }

        // True when a modifier requesting additive selection is held.
        private _isAdditiveEvent(e: MouseEvent): boolean {
            return e.ctrlKey || e.metaKey;
        }

        // Recomputes the selection from a marquee rectangle, combining it with the
        // snapshot taken at drag start when the drag is additive. Takes the drag
        // explicitly so pointer-up can finalize against the completed gesture after
        // this.drag has already been cleared.
        private _applyMarqueeSelection(drag?: ResourceTimelineMarqueeDrag | null): void {
            drag = drag || this.drag;
            if (!drag) return;

            const minX = Math.min(drag.startX, drag.currentX);
            const maxX = Math.max(drag.startX, drag.currentX);
            const minY = Math.min(drag.startY, drag.currentY);
            const maxY = Math.max(drag.startY, drag.currentY);

            const next = drag.additive ? new Set(drag.baseSelection) : new Set<string>();

            const c = this.config;
            // Only visit rows the marquee actually covers (content-space Y).
            let firstRow = this._rowIndexAtContentY(minY);
            if (firstRow < 0) firstRow = minY < 0 ? 0 : this._rows.length;
            let lastRow = this._rowIndexAtContentY(maxY);
            if (lastRow < 0) lastRow = maxY < 0 ? -1 : this._rows.length - 1;
            firstRow = Math.max(0, firstRow);
            lastRow = Math.min(this._rows.length - 1, lastRow);
            // Left edge of the marquee in time, used to binary-search the first
            // candidate bar per row instead of scanning from the start.
            const minTime = this.timeRange.start! + (minX / this._pixelsPerMs);

            for (let resourceIndex = firstRow; resourceIndex <= lastRow; resourceIndex++) {
                const resource = this._rows[resourceIndex].resource;
                const row = this.allocationsByResource.get(resource.id);
                if (!row) continue;
                const resourceAllocations = row.items;

                const firstIndex = this._firstVisibleAllocationIndex(row, minTime);
                for (let i = firstIndex; i < resourceAllocations.length; i++) {
                    const alloc = resourceAllocations[i];
                    // Sorted by startTime: once even the longest start edge starts
                    // right of the marquee, no later bar can be inside it.
                    if (this._timeToContentX(alloc.startTime - row.maxStartEdgeMs) > maxX) break;
                    // Bar horizontal bounds in content space, including edge bars.
                    const barStartX = this._timeToContentX(this._effectiveStartTime(alloc));
                    const barEndX = Math.max(barStartX + c.minBarWidth, this._timeToContentX(this._effectiveEndTime(alloc)));
                    if (barEndX < minX || barStartX > maxX) continue;
                    if (this._isOverflow(alloc)) continue;
                    const band = this._barContentBand(alloc, resourceIndex);
                    if (band.bottom < minY || band.top > maxY) continue;
                    next.add(alloc.id);
                }
            }

            this.selectedBars = next;
            // A live marquee selects as it goes, ahead of the report on release.
            this._syncEscapeClaim();
        }

        // ---- Editing (move / resize) ----

        // Returns the nearest bar under the given surface point and its resource row
        // index ({ alloc, resourceIndex }), or null. Mirrors the hit-testing used by
        // click selection so editing and selection agree on what is "under" a point.
        private _barAt(canvasX: number, canvasY: number): { alloc: ResourceTimelineAllocation; resourceIndex: number } | null {
            if (!this._isInContentArea(canvasX, canvasY)) return null;
            const resourceIndex = this.getYToResource(canvasY);
            if (resourceIndex === -1) return null;

            const resource = this._rows[resourceIndex].resource;
            const row = this._rowIndexFor(resource.id);
            const list = row.items;
            const tolerance = this.config.hitTolerance;
            const minBarWidth = this.config.minBarWidth;
            // The scan starts at the bars that can reach the click: a bar is hit up
            // to the tolerance past its end, and a short one is drawn (and hit) as
            // minBarWidth wide, so the lookup goes back by both, or the longest bar
            // of the row would be skipped right where it still takes the click.
            const lookupTime = this.getXToTime(canvasX - Math.max(0, tolerance) - Math.max(0, minBarWidth));
            const firstIndex = this._firstVisibleAllocationIndex(row, lookupTime);
            const rowCenterY = this.getResourceToY(resourceIndex) + this._rowHeight(resourceIndex) / 2;
            let best = null;
            let bestDy = Infinity;
            let bestDx = Infinity;
            for (let i = firstIndex; i < list.length; i++) {
                const alloc = list[i];
                if (this._isOverflow(alloc) && !this._isFocusedBar(alloc)) continue;
                const barX = this.getTimeToX(alloc.startTime);
                if (barX - row.maxStartEdgeMs * this._pixelsPerMs - tolerance > canvasX) break;
                const startPx = this.getTimeToX(this._effectiveStartTime(alloc));
                const barEndX = this.getTimeToX(alloc.endTime);
                const endPx = Math.max(this.getTimeToX(this._effectiveEndTime(alloc)), barX + minBarWidth);
                if (canvasX < startPx - tolerance || canvasX > endPx + tolerance) continue;
                // Vertical distance to the bar's drawn band (0 inside it) is the
                // primary criterion so stacked overlapping bars are told apart by
                // which one is under the pointer; horizontal mid distance breaks
                // ties so clicks on empty row space still pick the nearest bar.
                const barHeight = alloc.height && alloc.height > 0 ? alloc.height : this.config.barHeight;
                const barTop = rowCenterY + this._stackOffset(alloc) - barHeight / 2;
                const dy = canvasY < barTop ? barTop - canvasY
                    : canvasY > barTop + barHeight ? canvasY - barTop - barHeight
                    : 0;
                // Empty space of a row higher than usual belongs to no bar: one is
                // hit as far as an ordinary row reaches around it, or its texts do.
                if (dy > this.config.resourceHeight / 2) {
                    const box = this._decorationBox(alloc);
                    if (dy > (canvasY < barTop ? box.above : box.below)) continue;
                }
                const dx = Math.abs(canvasX - (barX + barEndX) / 2);
                if (dy < bestDy || (dy === bestDy && dx < bestDx)) {
                    bestDy = dy;
                    bestDx = dx;
                    best = alloc;
                }
            }
            return best ? { alloc: best, resourceIndex } : null;
        }

        // Classifies where on a bar a press landed: near the left/right edge of the
        // main bar (within editResizeHandlePx) resizes that end; anywhere else in
        // the middle moves the whole bar. Bars too narrow for two handles only move.
        // Locked bars are not editable (null): selection and tooltips still work.
        private _editZone(alloc: ResourceTimelineAllocation, canvasX: number): string | null {
            if (alloc.locked) return null;
            const handle = this.config.editResizeHandlePx;
            const barX = this.getTimeToX(alloc.startTime);
            const barEndX = this.getTimeToX(alloc.endTime);
            if (barEndX - barX >= handle * 2) {
                if (Math.abs(canvasX - barX) <= handle) return 'resize-start';
                if (Math.abs(canvasX - barEndX) <= handle) return 'resize-end';
            }
            return 'move';
        }

        private _editSnapMs(): number {
            const m = this.config.editSnapMinutes;
            return m > 0 ? m * 60000 : 0;
        }

        // Always a whole millisecond, continuous editing (EditSnapMinutes 0)
        // included: an edited instant reaches .NET as a long (OnAllocationChanging,
        // OnAllocationEdited, OnAllocationCreating), which System.Text.Json refuses
        // a fraction for - and a pointer delta divided by the scale is one.
        private _snapTime(t: number): number {
            const minutes = this.config.editSnapMinutes;
            if (!(minutes > 0)) return Math.round(t);
            if (this.config.snapToTimeZone === false) {
                const s = Math.max(1, Math.round(minutes * 60000));
                return Math.round(t / s) * s;
            }
            const time = this._time;
            if (!time) {
                const s = Math.max(1, Math.round(minutes * 60000));
                return Math.round(t / s) * s;
            }
            const p = time.parts(t);
            const dayStart = time.startOfDay(t);
            const dayEnd = time.nextDay(dayStart);
            const fromMidnight = p.hour * 60 + p.minute + p.second / 60;
            let snappedMin = Math.round(fromMidnight / minutes) * minutes;
            if (snappedMin <= 0) return dayStart;
            const dayLengthMin = (dayEnd - dayStart) / 60000;
            if (snappedMin >= dayLengthMin - 1e-9) return dayEnd;
            const h = Math.floor(snappedMin / 60);
            const m = Math.round(snappedMin - h * 60);
            if (h >= 24) return dayEnd;
            const ts = time.wallClockToTs(p.year, p.month, p.day, h, m, 0);
            const back = time.parts(ts);
            if (back.hour !== h || back.minute !== m) {
                // Skipped wall-clock (spring-forward): pick the nearer valid edge.
                const prev = Math.max(0, snappedMin - minutes);
                const prevH = Math.floor(prev / 60);
                const prevM = Math.round(prev - prevH * 60);
                const prevTs = prev <= 0
                    ? dayStart
                    : time.wallClockToTs(p.year, p.month, p.day, prevH, prevM, 0);
                const nextTs = dayEnd;
                return Math.abs(t - prevTs) <= Math.abs(nextTs - t) ? prevTs : nextTs;
            }
            // A repeated wall-clock time (fall-back) resolves to its first
            // occurrence; a time in the second one snaps within it rather than
            // jumping back by the length of the overlap.
            const later = ts + (time.offsetMs(ts) - time.offsetMs(t));
            if (later > ts && Math.abs(later - t) < Math.abs(ts - t)) {
                const again = time.parts(later);
                if (again.hour === h && again.minute === m) return later;
            }
            return ts;
        }

        // Step size for keyboard edits: the snap increment, or 15 minutes when
        // snapping is disabled (so a keypress still makes a meaningful change).
        private _editStepMs(): number {
            const m = this.config.editSnapMinutes;
            return (m > 0 ? m : 15) * 60000;
        }

        // Keyboard-driven move/resize of the focused allocation, mirroring the
        // pointer editing rules (snap, minimum duration, range and row clamping).
        // kind: 'move-time' | 'resize-end' | 'move-resource'; dir is -1 or +1.
        //
        // One edit at a time. A held Alt+Arrow repeats faster than the host
        // answers OnAllocationChanging, and an edit started from the unconfirmed
        // preview of the one before would record that preview as its previous
        // position: refusing both would then restore (here and in the app's own
        // instance) a position the host had refused as well. So the repeats
        // arriving while an answer is out are dropped, and the next one starts
        // from where the bar actually is. A pointer edit and a multi-bar move
        // share the flag (_commitEdit, _commitMultiMove, handlePointerDown).
        private async _keyboardEdit(kind: string, dir: number): Promise<void> {
            if (this._editPending) return;
            const alloc = this._focusAlloc;
            if (!alloc) return;

            const c = this.config;
            const step = this._editStepMs();
            const minDuration = Math.max(1, Math.round((c.editMinDurationMinutes || 0) * 60000));
            const duration = alloc.endTime - alloc.startTime;
            const rangeStart = this.timeRange.start!;
            const rangeEnd = this.timeRange.end!;

            let newStart = alloc.startTime;
            let newEnd = alloc.endTime;
            let newIndex = this._focusResource;
            // The text announcing the edit (a key of strings), and for a move to
            // another row the name of that row, which it is announced with.
            let verb: string;
            let target: string | null = null;

            if (kind === 'resize-end') {
                let ne = this._snapTime(alloc.endTime + dir * step);
                ne = Math.min(rangeEnd, Math.max(ne, alloc.startTime + minDuration));
                newEnd = ne;
                verb = 'resizedFormat';
            } else if (kind === 'resize-start') {
                let ns = this._snapTime(alloc.startTime + dir * step);
                ns = Math.max(rangeStart, Math.min(ns, alloc.endTime - minDuration));
                newStart = ns;
                verb = 'resizedFormat';
            } else if (kind === 'move-resource') {
                newIndex = Math.max(0, Math.min(this._rows.length - 1, this._focusResource + dir));
                if (newIndex === this._focusResource) return;
                verb = 'movedToResourceFormat';
                target = this._rows[newIndex].resource.name;
            } else { // move-time
                let ns = this._snapTime(alloc.startTime + dir * step);
                let ne = ns + duration;
                if (ns < rangeStart) { ns = rangeStart; ne = ns + duration; }
                if (ne > rangeEnd) { ne = rangeEnd; ns = ne - duration; }
                newStart = ns;
                newEnd = ne;
                verb = 'movedFormat';
            }

            if (newStart === alloc.startTime && newEnd === alloc.endTime && newIndex === this._focusResource) {
                return;
            }

            const nextResourceId = newIndex !== this._focusResource
                ? this._rows[newIndex].resource.id
                : alloc.resourceId;
            if (this.config.allowOverlap === false &&
                this._overlapsUnlocked(nextResourceId, newStart, newEnd, alloc.id)) {
                this._announce(this._text('editRefusedOverlap'));
                return;
            }

            const prevResourceId = alloc.resourceId;
            const prevStartTime = alloc.startTime;
            const prevEndTime = alloc.endTime;
            alloc.startTime = newStart;
            alloc.endTime = newEnd;
            if (newIndex !== this._focusResource) alloc.resourceId = this._rows[newIndex].resource.id;

            this._reindexAllocation(alloc, prevResourceId, prevStartTime);
            this._focusResource = newIndex;
            this._scrollFocusIntoView();
            this.render();

            const changeKind = kind === 'move-time' || kind === 'move-resource' ? 'move' : 'resize';
            const generation = this._dataGeneration;
            let allowed: boolean;
            this._editPending = true;
            try {
                allowed = await this._askHostChanging(
                    alloc, prevResourceId, prevStartTime, prevEndTime, changeKind);
            } finally {
                this._editPending = false;
            }
            // The data was replaced while the host answered: the bar is no longer
            // loaded, so there is nothing to revert or to report.
            if (generation !== this._dataGeneration) return;
            if (!allowed) {
                this._revertEdit(alloc, prevResourceId, prevStartTime, prevEndTime);
                this._announce(this._text('editRefused'));
                return;
            }
            this._announceEdit(alloc, verb, target);
            this._notifyEdit(alloc);
        }

        // Announces a keyboard edit: `verb` is the key of its text (resizedFormat,
        // movedFormat, or movedToResourceFormat with `target`, the name of the row
        // the bar moved to), announced with the bar's new time range.
        private _announceEdit(alloc: ResourceTimelineAllocation, verb: string, target: string | null): void {
            const start = this._time.formatDateTime(alloc.startTime);
            const end = this._time.formatDateTime(alloc.endTime);
            this._announce(target !== null
                ? this._text(verb, target, start, end)
                : this._text(verb, start, end));
        }

        // Recomputes the previewed start/end (and target resource for a move) from
        // the current pointer position, applying snapping, the minimum duration, and
        // the timeline's overall range as constraints. Sets edit.moved once the
        // preview actually differs from the original.
        private _applyEditPreview(content: { x: number; y: number }, canvasY: number): void {
            // Only called while an edit is in progress (handlePointerMove).
            const ed = this.edit!;
            const c = this.config;
            ed.pointerY = content.y;
            const duration = ed.origEnd - ed.origStart;
            const deltaTime = this._pixelsPerMs > 0 ? (content.x - ed.grabX) / this._pixelsPerMs : 0;
            const minDuration = Math.max(1, Math.round((c.editMinDurationMinutes || 0) * 60000));
            const rangeStart = this.timeRange.start!;
            const rangeEnd = this.timeRange.end!;

            if (ed.mode === 'resize-start') {
                let ns = this._snapTime(ed.origStart + deltaTime);
                ns = Math.max(rangeStart, Math.min(ns, ed.origEnd - minDuration));
                ed.previewStart = ns;
                ed.previewEnd = ed.origEnd;
            } else if (ed.mode === 'resize-end') {
                let ne = this._snapTime(ed.origEnd + deltaTime);
                ne = Math.min(rangeEnd, Math.max(ne, ed.origStart + minDuration));
                ed.previewStart = ed.origStart;
                ed.previewEnd = ne;
            } else if (ed.mode === 'create') {
                const pointerTime = this._snapTime(ed.origStart + deltaTime);
                let ns = Math.min(ed.origStart, pointerTime);
                let ne = Math.max(ed.origStart, pointerTime);
                if (ne - ns < minDuration) ne = ns + minDuration;
                ns = Math.max(rangeStart, ns);
                ne = Math.min(rangeEnd, Math.max(ne, ns + minDuration));
                if (ne > rangeEnd) {
                    ne = rangeEnd;
                    ns = Math.max(rangeStart, ne - minDuration);
                }
                ed.previewStart = ns;
                ed.previewEnd = ne;
                if (this._rows.length) {
                    const contentY = canvasY - c.timeAxisHeight + this.scrollY;
                    let row = this._nearestRowAtContentY(contentY);
                    if (row < 0) {
                        row = contentY < 0 ? 0 : this._rows.length - 1;
                    }
                    ed.previewResourceIndex = Math.max(0, Math.min(this._rows.length - 1, row));
                }
            } else { // move
                let ns = this._snapTime(ed.origStart + deltaTime);
                let ne = ns + duration;
                if (ns < rangeStart) { ns = rangeStart; ne = ns + duration; }
                if (ne > rangeEnd) { ne = rangeEnd; ns = ne - duration; }
                ed.previewStart = ns;
                ed.previewEnd = ne;
                if (c.allowResourceChange && this._rows.length) {
                    const contentY = canvasY - c.timeAxisHeight + this.scrollY;
                    let row = this._nearestRowAtContentY(contentY);
                    if (row < 0) {
                        row = contentY < 0 ? 0 : this._rows.length - 1;
                    }
                    ed.previewResourceIndex = Math.max(0, Math.min(this._rows.length - 1, row));
                }
            }

            if (ed.previewStart !== ed.origStart ||
                ed.previewEnd !== ed.origEnd ||
                ed.previewResourceIndex !== ed.origResourceIndex) {
                ed.moved = true;
            }
        }

        private _isCreateEmptyDrag(): boolean {
            return String(this.config.emptyDragAction || 'marquee').toLowerCase() === 'create';
        }

        // Applies a completed edit to the underlying allocation, re-indexes (start
        // time and/or resource may have changed, affecting sort order and the
        // per-resource lists), asks the host to confirm, and on success notifies
        // .NET. On refusal (overlap or host false) restores the original times.
        private async _commitEdit(ed: ResourceTimelineEditGesture): Promise<void> {
            if (ed.mode === 'create') {
                await this._commitCreate(ed);
                return;
            }
            // Another edit is still waiting for the host: this one would record
            // that edit's unconfirmed preview as its previous position (see
            // _keyboardEdit), so it is dropped and the bar stays where it is.
            if (this._editPending) {
                this.render();
                return;
            }
            if (ed.mode === 'move' && ed.companions && ed.companions.length) {
                await this._commitMultiMove(ed, ed.companions);
                return;
            }
            const alloc = ed.alloc;
            const newResource = this._rows[ed.previewResourceIndex]
                && this._rows[ed.previewResourceIndex].resource;
            const nextResourceId = newResource ? newResource.id : alloc.resourceId;
            const kind = ed.mode === 'move' ? 'move' : 'resize';

            if (this.config.allowOverlap === false &&
                this._overlapsUnlocked(nextResourceId, ed.previewStart, ed.previewEnd, alloc.id)) {
                this._announce(this._text('editRefusedOverlap'));
                this.render();
                return;
            }

            const prevResourceId = alloc.resourceId;
            const prevStartTime = alloc.startTime;
            const prevEndTime = alloc.endTime;
            alloc.startTime = ed.previewStart;
            alloc.endTime = ed.previewEnd;
            if (newResource) alloc.resourceId = newResource.id;

            this._reindexAllocation(alloc, prevResourceId, prevStartTime);
            // Stack depth (and therefore row heights / scroll spacer) may have
            // changed; relayout rather than a plain repaint.
            this._relayout();

            const generation = this._dataGeneration;
            let allowed: boolean;
            this._editPending = true;
            try {
                allowed = await this._askHostChanging(
                    alloc, prevResourceId, prevStartTime, prevEndTime, kind);
            } finally {
                this._editPending = false;
            }
            // Replaced while the host answered: see _keyboardEdit.
            if (generation !== this._dataGeneration) return;
            if (!allowed) {
                this._revertEdit(alloc, prevResourceId, prevStartTime, prevEndTime);
                this._announce(this._text('editRefused'));
                return;
            }
            this._notifyEdit(alloc);
        }

        // The other selected bars a press on a selected one moves along with it.
        // Runs on every such press, so the bars are looked up through one id map
        // built here - one pass over the allocations - rather than one search of
        // them per selected id.
        private _companionEdits(primary: ResourceTimelineAllocation): ResourceTimelineEditCompanion[] {
            if (!this.selectedBars.has(primary.id) || this.selectedBars.size < 2) return [];
            const byId = new Map<string, ResourceTimelineAllocation>();
            for (let i = 0; i < this.allocations.length; i++) {
                const a = this.allocations[i];
                if (this.selectedBars.has(a.id)) byId.set(a.id, a);
            }
            const out = [];
            for (const id of this.selectedBars) {
                if (id === primary.id) continue;
                const alloc = byId.get(id);
                if (!alloc || alloc.locked) continue;
                const idx = this._rowIndexById.get(alloc.resourceId);
                if (idx === undefined) continue;
                out.push({
                    alloc,
                    origStart: alloc.startTime,
                    origEnd: alloc.endTime,
                    origResourceId: alloc.resourceId,
                    origResourceIndex: idx
                });
            }
            return out;
        }

        private async _commitMultiMove(ed: ResourceTimelineEditGesture, companions: ResourceTimelineEditCompanion[]): Promise<void> {
            // See _commitEdit: no commit while another one waits for the host.
            if (this._editPending) {
                this.render();
                return;
            }
            const deltaT = ed.previewStart - ed.origStart;
            const deltaRow = ed.previewResourceIndex - ed.origResourceIndex;
            const except = new Set([ed.alloc.id]);
            for (const c of companions) except.add(c.alloc.id);
            const moves = [{
                alloc: ed.alloc,
                start: ed.previewStart,
                end: ed.previewEnd,
                resourceIndex: ed.previewResourceIndex,
                prevResourceId: ed.origResourceId,
                prevStart: ed.origStart,
                prevEnd: ed.origEnd
            }];
            for (const c of companions) {
                const idx = Math.max(0, Math.min(this._rows.length - 1,
                    c.origResourceIndex + (this.config.allowResourceChange ? deltaRow : 0)));
                moves.push({
                    alloc: c.alloc,
                    start: c.origStart + deltaT,
                    end: c.origEnd + deltaT,
                    resourceIndex: idx,
                    prevResourceId: c.origResourceId,
                    prevStart: c.origStart,
                    prevEnd: c.origEnd
                });
            }
            for (const m of moves) {
                const resource = this._rows[m.resourceIndex] && this._rows[m.resourceIndex].resource;
                const rid = resource ? resource.id : m.alloc.resourceId;
                if (this.config.allowOverlap === false
                    && this._overlapsUnlocked(rid, m.start, m.end, except)) {
                    this._announce(this._text('editRefusedOverlap'));
                    this.render();
                    return;
                }
            }
            // Re-filed as one batch, and laid out once, however many bars move.
            const moved = new Set<ResourceTimelineRowIndex>();
            for (const m of moves) {
                const resource = this._rows[m.resourceIndex] && this._rows[m.resourceIndex].resource;
                m.alloc.startTime = m.start;
                m.alloc.endTime = m.end;
                if (resource) m.alloc.resourceId = resource.id;
                this._reindexAllocation(m.alloc, m.prevResourceId, m.prevStart, moved);
            }
            this._finishReindex(moved);
            this._relayout();
            const generation = this._dataGeneration;
            let allowed: boolean;
            this._editPending = true;
            try {
                allowed = await this._askHostChangingMany(moves, 'move');
            } finally {
                this._editPending = false;
            }
            // Replaced while the host answered: see _keyboardEdit.
            if (generation !== this._dataGeneration) return;
            if (!allowed) {
                const reverted = new Set<ResourceTimelineRowIndex>();
                for (const m of moves) {
                    this._revertEdit(m.alloc, m.prevResourceId, m.prevStart, m.prevEnd, reverted);
                }
                this._finishReindex(reverted);
                this._relayout();
                this._announce(this._text('editRefused'));
                return;
            }
            for (const m of moves) this._notifyEdit(m.alloc);
        }

        private async _commitCreate(ed: ResourceTimelineEditGesture): Promise<void> {
            const resource = this._rows[ed.previewResourceIndex]
                && this._rows[ed.previewResourceIndex].resource;
            if (!resource) {
                this.render();
                return;
            }
            if (this.config.allowOverlap === false &&
                this._overlapsUnlocked(resource.id, ed.previewStart, ed.previewEnd, null)) {
                this._announce(this._text('editRefusedOverlap'));
                this.render();
                return;
            }
            if (!this.dotNetRef) {
                this.render();
                return;
            }
            const generation = this._dataGeneration;
            let created: ResourceTimelineAllocation | null;
            try {
                created = await this.dotNetRef.invokeMethodAsync<ResourceTimelineAllocation | null>(
                    'OnAllocationCreating', resource.id, ed.previewStart, ed.previewEnd);
            } catch (error) {
                console.error('BitResourceTimeline create callback failed:', error);
                this.render();
                return;
            }
            // The bar was drawn on data replaced while the host built it.
            if (generation !== this._dataGeneration) return;
            if (!created || !created.id) {
                this.render();
                return;
            }
            this.upsertAllocations([created]);
            this._notifyEdit(created);
        }

        // True when another unlocked bar on `resourceId` occupies overlapping
        // time (touching end-to-start is not an overlap). `exceptId` is the bar
        // being edited, so it does not conflict with itself.
        private _overlapsUnlocked(resourceId: string, start: number, end: number, exceptId: string | Set<string> | null): boolean {
            const row = this.allocationsByResource.get(resourceId);
            if (!row) return false;
            const except = exceptId instanceof Set
                ? exceptId
                : new Set(exceptId != null && exceptId !== '' ? [exceptId] : []);
            for (let i = 0; i < row.items.length; i++) {
                const other = row.items[i];
                if (except.has(other.id) || other.locked) continue;
                if (start < other.endTime && end > other.startTime) return true;
            }
            return false;
        }

        // Puts an edited bar back where it was. With a `batch` (see
        // _reindexAllocation) the caller finishes the re-index and lays out once,
        // after every bar of a multi-bar edit has been put back.
        private _revertEdit(alloc: ResourceTimelineAllocation, prevResourceId: string, prevStartTime: number, prevEndTime: number, batch?: Set<ResourceTimelineRowIndex>): void {
            const currentResourceId = alloc.resourceId;
            const currentStartTime = alloc.startTime;
            alloc.startTime = prevStartTime;
            alloc.endTime = prevEndTime;
            alloc.resourceId = prevResourceId;
            this._reindexAllocation(alloc, currentResourceId, currentStartTime, batch);
            if (this._focusAlloc === alloc) {
                const idx = this._rowIndexById.get(prevResourceId);
                if (idx !== undefined) this._focusResource = idx;
            }
            if (!batch) this._relayout();
        }

        private async _askHostChanging(alloc: ResourceTimelineAllocation, prevResourceId: string, prevStart: number, prevEnd: number, kind: string): Promise<boolean> {
            if (!this.dotNetRef) return true;
            try {
                const allowed = await this.dotNetRef.invokeMethodAsync<boolean>(
                    'OnAllocationChanging',
                    alloc.id, alloc.resourceId, alloc.startTime, alloc.endTime,
                    prevResourceId, prevStart, prevEnd, kind);
                return allowed !== false;
            } catch (error) {
                console.error('BitResourceTimeline changing callback failed:', error);
                return false;
            }
        }

        private async _askHostChangingMany(moves: ResourceTimelineMove[], kind: string): Promise<boolean> {
            if (!this.dotNetRef) return true;
            if (moves.length === 1) {
                const m = moves[0];
                return this._askHostChanging(m.alloc, m.prevResourceId, m.prevStart, m.prevEnd, kind);
            }
            try {
                const allowed = await this.dotNetRef.invokeMethodAsync<boolean>(
                    'OnAllocationsChanging',
                    moves.map(m => m.alloc.id),
                    moves.map(m => m.alloc.resourceId),
                    moves.map(m => m.alloc.startTime),
                    moves.map(m => m.alloc.endTime),
                    moves.map(m => m.prevResourceId),
                    moves.map(m => m.prevStart),
                    moves.map(m => m.prevEnd),
                    kind);
                return allowed !== false;
            } catch (error) {
                console.error('BitResourceTimeline changing callback failed:', error);
                return false;
            }
        }

        private _notifyEdit(alloc: ResourceTimelineAllocation): void {
            if (!this.dotNetRef) return;
            this.dotNetRef.invokeMethodAsync(
                'OnAllocationEdited', alloc.id, alloc.resourceId, alloc.startTime, alloc.endTime)
                .catch((error) => console.error('BitResourceTimeline edit callback failed:', error));
        }

        // Handles a plain hover (no button held): updates the edit cursor (when
        // editable) and the hover tooltip (when enabled) for whatever is under the
        // pointer. A single hit-test drives both to keep hover cheap.
        private _onHoverMove(e: PointerEvent): void {
            if (this._tooltip) this._tooltip.trackPointer(e.clientX, e.clientY);
            const { x, y } = this._eventToCanvas(e);
            this._hoverAt(x, y, e.clientX, e.clientY);
        }

        // The hover itself, in surface coordinates. A +N marker wins over the bars
        // beneath it, exactly as it does for a click.
        private _hoverAt(canvasX: number, canvasY: number, clientX: number, clientY: number): void {
            const inContent = this._isInContentArea(canvasX, canvasY);
            const overflow = inContent ? this._overflowAt(canvasX, canvasY) : null;
            const hit = inContent && !overflow ? this._barAt(canvasX, canvasY) : null;

            if (this.config.editable) {
                const zone = hit && this._editZone(hit.alloc, canvasX);
                const cursor = zone === 'move' ? 'move' : zone ? 'ew-resize' : '';
                this._setCursor(cursor);
            }

            if (!this.config.showTooltips) {
                // A tooltip shown before they were turned off goes away too.
                if (this._tooltip) this._tooltip.hide();
                this._notifyHover(null, clientX, clientY);
                return;
            }

            if (overflow) {
                // A marker is not a bar, so there is no allocation to hand a
                // TooltipTemplate: the built-in tooltip lists what is behind it
                // whether or not a template is set. Any template showing for a bar
                // is dismissed, since no bar is hovered now.
                this._notifyHover(null, clientX, clientY);
                this._ensureTooltip().show(
                    overflow.bars,
                    this._buildOverflowTooltip(overflow.bars),
                    this.config.tooltipDelayMs);
                return;
            }
            if (!hit) { this._hideTooltip(); return; }

            this._notifyHover(hit.alloc.id, clientX, clientY);
            if (this.config.tooltipTemplate) return;

            const resource = this._rows[hit.resourceIndex].resource;
            this._ensureTooltip().show(
                hit.alloc,
                this._buildTooltip(hit.alloc, resource),
                this.config.tooltipDelayMs);
        }

        // Builds the tooltip text for an allocation: its explicit `tooltip` field if
        // set, otherwise a default from its label, resource name and time range.
        private _buildTooltip(alloc: ResourceTimelineAllocation, resource: ResourceTimelineResource | null): string {
            if (alloc.tooltip) return String(alloc.tooltip);
            const parts = [];
            const label = this._barLabel(alloc);
            if (label) parts.push(label);
            if (resource) parts.push(resource.name);
            parts.push(this._barTimeRange(alloc));
            return parts.join('\n');
        }

        // Builds the tooltip text for a +N marker: how many bars the lane cap hid
        // there, then one line each. Long clusters are cut off rather than allowed
        // to grow a tooltip taller than the viewport - the marker selects them all
        // on click, which is the way to see the rest.
        private _buildOverflowTooltip(bars: ResourceTimelineAllocation[]): string {
            const count = bars.length;
            const lines = [this._text(count === 1 ? 'hiddenAllocationFormat' : 'hiddenAllocationsFormat', count)];
            const listed = Math.min(count, MAX_OVERFLOW_TOOLTIP_BARS);
            for (let i = 0; i < listed; i++) {
                const label = this._barLabel(bars[i]);
                const range = this._barTimeRange(bars[i]);
                lines.push(label ? this._text('hiddenAllocationItemFormat', label, range) : range);
            }
            if (count > listed) lines.push(this._text('moreHiddenAllocationsFormat', count - listed));
            return lines.join('\n');
        }

        // Shortest text that identifies a bar: the first of its texts (see
        // BAR_TEXT_LABEL_ORDER), falling back to the first line of a
        // host-supplied tooltip.
        private _barLabel(alloc: ResourceTimelineAllocation): string {
            const label = barTextLabel(alloc);
            if (label) return label;
            return alloc.tooltip ? String(alloc.tooltip).split('\n')[0] : '';
        }

        private _barTimeRange(alloc: ResourceTimelineAllocation): string {
            return this._text('timeRangeFormat',
                this._time.formatDateTime(alloc.startTime), this._time.formatDateTime(alloc.endTime));
        }

        // Created on first hover: a timeline that is never hovered never puts an
        // element on <body>. Restyled in place by an options or theme change (see
        // _reconfigure).
        private _ensureTooltip(): ResourceTimelineTooltip {
            if (!this._tooltip) {
                this._tooltip = new ResourceTimelineTooltip(this._tooltipStyle());
            }
            return this._tooltip;
        }

        private _hideTooltip(): void {
            if (this._tooltip) this._tooltip.hide();
            this._notifyHover(null, 0, 0);
        }

        private _notifyHover(id: string | null, clientX: number, clientY: number): void {
            if (!this.dotNetRef || !this.config.tooltipTemplate) return;
            const next = id || null;
            if (this._lastHoverId === next) return;
            this._lastHoverId = next;
            this.dotNetRef.invokeMethodAsync('OnBarHover', next, clientX, clientY)
                .catch((error) => console.error('BitResourceTimeline hover callback failed:', error));
        }

        // Time -> content-space X (scroll-independent), mirroring getTimeToX.
        private _timeToContentX(time: number): number {
            return (time - this.timeRange.start!) * this._pixelsPerMs;
        }

        // Effective start/end times of an allocation, extended to cover any
        // start/end edge (delay) bars. Used so edge bars count as part of the bar
        // for hit-testing and selection.
        private _effectiveStartTime(alloc: ResourceTimelineAllocation): number {
            const edge = alloc.startBar && alloc.startBar.duration > 0 ? alloc.startBar.duration : 0;
            return alloc.startTime - edge;
        }

        private _effectiveEndTime(alloc: ResourceTimelineAllocation): number {
            const edge = alloc.endBar && alloc.endBar.duration > 0 ? alloc.endBar.duration : 0;
            return alloc.endTime + edge;
        }

        // Clears the selection without notifying .NET.
        private _clearSelectionInternal(): void {
            if (this.selectedBars.size === 0) return;
            this.selectedBars.clear();
            this.render();
            this._notifySelection();
        }

        // A data load (setData, beginData, beginWindowed) replaces every bar, so
        // the selection goes with them - and is reported like any other change of
        // it, or the app would keep showing and acting on ids that are gone. The
        // load paints on its own, so nothing is rendered here.
        private _resetSelectionForLoad(): void {
            if (this.selectedBars.size === 0) {
                this._syncEscapeClaim();
                return;
            }
            this.selectedBars.clear();
            this._notifySelection();
        }

        // True when `a` and `b` hold the same ids in the same order (Set insertion
        // order is selection order). Used so a click that leaves the selection
        // unchanged does not raise OnSelectionChanged.
        private _selectionEquals(a: Set<string> | null | undefined, b: Set<string> | null | undefined): boolean {
            if (a === b) return true;
            if (!a || !b || a.size !== b.size) return false;
            const ia = a.values();
            const ib = b.values();
            for (let i = 0; i < a.size; i++) {
                if (ia.next().value !== ib.next().value) return false;
            }
            return true;
        }

        // Renders and notifies .NET only when selectedBars differs from `previous`.
        private _commitSelectionIfChanged(previous: Set<string>): boolean {
            if (this._selectionEquals(previous, this.selectedBars)) return false;
            this.render();
            this._notifySelection();
            return true;
        }

        // Notifies .NET of the current selection state. Only the allocation ids
        // cross the interop boundary (the host resolves them against its own
        // data); sending the full objects could exceed Blazor Server's SignalR
        // message size limit for large marquee selections.
        private _notifySelection(): void {
            // Every reported change of the selection passes here, which is what
            // the Escape claim follows.
            this._syncEscapeClaim();
            if (!this.dotNetRef) return;

            const ids = Array.from(this.selectedBars);
            this.dotNetRef.invokeMethodAsync('OnSelectionUpdated', ids)
                .catch((error) => console.error('BitResourceTimeline selection callback failed:', error));
        }

        // Keeps data-bit-esc="claim" on the wrapper exactly while an Escape pressed
        // in it would do something - clear a selection (see handleKeyDown), which
        // a disabled timeline does not. The library's Escape coordination
        // (Utils.claimEscape) reads it as the key goes down, so a dialog or a panel
        // around the timeline leaves that press to the timeline and closes on the
        // next one. Called wherever the selection, the time range or the disabled
        // option changes.
        private _syncEscapeClaim(): void {
            const claim = !this.config.disabled && this.selectedBars.size > 0 && this._hasTimeRange();
            if (claim === this._escClaimed) return;
            const wrapper = this.wrapper;
            // An engine built without a DOM (the tests' bare engines) has nothing to mark.
            if (!wrapper || typeof wrapper.setAttribute !== 'function') return;
            this._escClaimed = claim;
            if (claim) wrapper.setAttribute('data-bit-esc', 'claim');
            else wrapper.removeAttribute('data-bit-esc');
        }

        // ---- Public API invoked from .NET ----

        // Returns the fixed layout dimensions so the host can position overlays
        // (such as the top-start corner template) over the surface.
        public getLayout(): { resourceAxisWidth: number; timeAxisHeight: number; resourceHeight: number; resourceIndent: number } {
            return {
                resourceAxisWidth: this.config.resourceAxisWidth,
                timeAxisHeight: this.config.timeAxisHeight,
                resourceHeight: this.config.resourceHeight,
                resourceIndent: this.config.resourceIndent
            };
        }

        // ---- Resource-axis resize (left-panel splitter) ----

        // Hit-area width of the divider. Centered on the axis edge so a few
        // pixels on each side still grab, including when the HTML overlay covers
        // the painted border.
        public static get AXIS_SPLITTER_PX(): number { return 8; }

        // Inclusive min/max for the resource column. The viewport always keeps
        // 100px of content area (matching _updateScale's visible-width floor);
        // a configured max of 0 means "no host cap".
        private _resourceAxisWidthBounds(): { min: number; max: number } {
            const min = Math.max(1, this.config.resourceAxisMinWidth || 1);
            const viewportMax = Math.max(min, this._viewportW - 100);
            const configuredMax = this.config.resourceAxisMaxWidth;
            const max = configuredMax > 0 ? Math.min(configuredMax, viewportMax) : viewportMax;
            return { min, max: Math.max(min, max) };
        }

        private _clampResourceAxisWidth(width: number): number {
            const { min, max } = this._resourceAxisWidthBounds();
            const n = Number(width);
            if (!Number.isFinite(n)) return min;
            return Math.round(Math.min(Math.max(n, min), max));
        }

        // Applies a new column width: updates config, the HTML overlays that
        // Blazor sizes from getLayout(), the splitter, and the scene. notify
        // (default false) reports the committed width to .NET - used on pointer
        // up and keyboard, not on every pointermove.
        private _setResourceAxisWidth(width: number, notify?: boolean): number {
            const prev = this.config.resourceAxisWidth;
            const next = this._clampResourceAxisWidth(width);
            if (next !== prev) {
                this.config.resourceAxisWidth = next;
                this._configGen++;
                this._syncAxisOverlays();
                if (this._hasTimeRange()) {
                    this._relayout();
                } else {
                    this.render();
                    this._syncAxisSplitterChrome();
                }
            } else {
                this._syncAxisSplitterChrome();
            }
            if (notify && next !== prev) this._notifyResourceAxisWidth(next);
            return next;
        }

        private _notifyResourceAxisWidth(width: number): void {
            if (!this.dotNetRef) return;
            this.dotNetRef.invokeMethodAsync('OnResourceAxisResized', width)
                .catch((error) => console.error(
                    'BitResourceTimeline resource-axis resize callback failed:', error));
        }

        // Writes the live width onto the Blazor-owned overlay and top-start
        // corner so they track the drag without a round-trip per pointermove.
        // C# catches up from OnResourceAxisResized after the gesture commits.
        private _syncAxisOverlays(): void {
            const parent = this.wrapper && this.wrapper.parentElement;
            if (!parent) return;
            const w = this.config.resourceAxisWidth + 'px';
            const overlay = parent.querySelector<HTMLElement>('.bit-rtm-rov');
            if (overlay) overlay.style.width = w;
            const corner = parent.querySelector<HTMLElement>('.bit-rtm-cnr');
            if (corner) corner.style.width = w;
        }

        // Also where the splitter follows the options it reads after creation:
        // the focus color, its accessible name (strings) and the disabled state,
        // which takes it out of the tab order.
        private _syncAxisSplitterChrome(): void {
            if (!this.config.resourceAxisResizable) {
                if (this._axisSplitter) this._axisSplitter.style.display = 'none';
                return;
            }
            const el = this._ensureAxisSplitter();
            if (!el) return;
            el.style.display = '';
            el.style.left = this.config.resourceAxisWidth + 'px';
            el.style.setProperty('--bit-rtm-spl-clr', this.config.colors.focus);
            const label = this._text('resizeResourceColumn');
            if (el.getAttribute('aria-label') !== label) el.setAttribute('aria-label', label);
            const disabled = !!this.config.disabled;
            const tabIndex = disabled ? -1 : 0;
            if (el.tabIndex !== tabIndex) el.tabIndex = tabIndex;
            if (disabled) el.setAttribute('aria-disabled', 'true');
            else el.removeAttribute('aria-disabled');
            this._updateAxisSplitterAria();
        }

        private _updateAxisSplitterAria(): void {
            const el = this._axisSplitter;
            if (!el) return;
            const { min, max } = this._resourceAxisWidthBounds();
            el.setAttribute('aria-valuemin', String(min));
            el.setAttribute('aria-valuemax', String(max));
            el.setAttribute('aria-valuenow', String(this.config.resourceAxisWidth));
        }

        private _ensureAxisSplitter(): HTMLElement | null {
            if (this._axisSplitter) return this._axisSplitter;
            const parent = this.wrapper && this.wrapper.parentElement;
            if (!parent) return null;

            const el = document.createElement('div');
            el.className = 'bit-rtm-spl';
            el.setAttribute('role', 'separator');
            el.setAttribute('aria-orientation', 'vertical');
            el.setAttribute('aria-label', this._text('resizeResourceColumn'));
            el.tabIndex = 0;

            this._onAxisSplitterPointerDown = (e) => this._handleAxisSplitterPointerDown(e);
            this._onAxisSplitterPointerMove = (e) => this._handleAxisSplitterPointerMove(e);
            this._onAxisSplitterPointerUp = (e) => this._handleAxisSplitterPointerUp(e);
            this._onAxisSplitterPointerCancel = (e) => this._handleAxisSplitterPointerCancel(e);
            this._onAxisSplitterKeyDown = (e) => this._handleAxisSplitterKeyDown(e);

            el.addEventListener('pointerdown', this._onAxisSplitterPointerDown);
            el.addEventListener('pointermove', this._onAxisSplitterPointerMove);
            el.addEventListener('pointerup', this._onAxisSplitterPointerUp);
            el.addEventListener('pointercancel', this._onAxisSplitterPointerCancel);
            el.addEventListener('keydown', this._onAxisSplitterKeyDown);

            parent.appendChild(el);
            this._axisSplitter = el;
            return el;
        }

        private _teardownAxisSplitter(): void {
            this._endAxisResize(null);
            const el = this._axisSplitter;
            if (!el) return;
            el.removeEventListener('pointerdown', this._onAxisSplitterPointerDown);
            el.removeEventListener('pointermove', this._onAxisSplitterPointerMove);
            el.removeEventListener('pointerup', this._onAxisSplitterPointerUp);
            el.removeEventListener('pointercancel', this._onAxisSplitterPointerCancel);
            el.removeEventListener('keydown', this._onAxisSplitterKeyDown);
            el.remove();
            this._axisSplitter = null;
        }

        // The splitter of a disabled timeline is inert (see _syncAxisSplitterChrome).
        private _handleAxisSplitterPointerDown(e: PointerEvent): void {
            if (!this.config.resourceAxisResizable || this.config.disabled) return;
            if (e.pointerType !== 'touch' && e.button !== 0) return;
            e.preventDefault();
            e.stopPropagation();
            this._hideTooltip();
            try { (e.currentTarget as Element).setPointerCapture(e.pointerId); } catch { /* ignore */ }
            this._axisResize = {
                pointerId: e.pointerId,
                startX: e.clientX,
                startWidth: this.config.resourceAxisWidth
            };
            this._axisSplitter!.classList.add('bit-rtm-spl-drg');
            this._lockAxisResizeCursor();
            this._axisSplitter!.focus({ preventScroll: true });
        }

        private _handleAxisSplitterPointerMove(e: PointerEvent): void {
            if (!this._axisResize || e.pointerId !== this._axisResize.pointerId) return;
            e.preventDefault();
            const dx = e.clientX - this._axisResize.startX;
            this._setResourceAxisWidth(this._axisResize.startWidth + dx, false);
        }

        private _handleAxisSplitterPointerUp(e: PointerEvent): void {
            if (!this._axisResize || e.pointerId !== this._axisResize.pointerId) return;
            const startWidth = this._axisResize.startWidth;
            this._endAxisResize(e.pointerId);
            const width = this.config.resourceAxisWidth;
            if (width !== startWidth) this._notifyResourceAxisWidth(width);
        }

        private _handleAxisSplitterPointerCancel(e: PointerEvent): void {
            if (!this._axisResize || e.pointerId !== this._axisResize.pointerId) return;
            const startWidth = this._axisResize.startWidth;
            this._endAxisResize(e.pointerId);
            this._setResourceAxisWidth(startWidth, false);
        }

        private _endAxisResize(pointerId: number | null): void {
            const drag = this._axisResize;
            this._axisResize = null;
            if (this._axisSplitter) this._axisSplitter.classList.remove('bit-rtm-spl-drg');
            this._unlockAxisResizeCursor();
            if (drag && pointerId != null) {
                try { this._axisSplitter && this._axisSplitter.releasePointerCapture(pointerId); }
                catch { /* ignore */ }
            }
        }

        private _lockAxisResizeCursor(): void {
            if (this._axisResizeCursorLocked) return;
            if (typeof document === 'undefined' || !document.body) return;
            this._axisResizeCursorLocked = true;
            this._prevBodyCursor = document.body.style.cursor;
            this._prevBodyUserSelect = document.body.style.userSelect;
            document.body.style.cursor = 'col-resize';
            document.body.style.userSelect = 'none';
        }

        private _unlockAxisResizeCursor(): void {
            if (!this._axisResizeCursorLocked) return;
            this._axisResizeCursorLocked = false;
            if (typeof document === 'undefined' || !document.body) return;
            document.body.style.cursor = this._prevBodyCursor || '';
            document.body.style.userSelect = this._prevBodyUserSelect || '';
        }

        private _handleAxisSplitterKeyDown(e: KeyboardEvent): void {
            if (!this.config.resourceAxisResizable || this.config.disabled) return;
            const key = e.key;
            const { min, max } = this._resourceAxisWidthBounds();
            let next = null;
            const step = e.shiftKey ? 50 : 10;
            if (key === 'ArrowLeft') next = this.config.resourceAxisWidth - step;
            else if (key === 'ArrowRight') next = this.config.resourceAxisWidth + step;
            else if (key === 'Home') next = min;
            else if (key === 'End') next = max;
            else return;
            e.preventDefault();
            e.stopPropagation();
            this._setResourceAxisWidth(next, true);
        }

        // ---- HTML resource-column template ----

        // Enables the HTML resource-column overlay: the renderer stops drawing
        // labels, the overlay element is translated to follow vertical scroll, and
        // the current rows are reported to .NET so it can render the templates.
        public enableResourceTemplate(overlayInner: HTMLElement | null): void {
            this.config.resourceTemplate = true;
            this._configGen++;
            this._resourceOverlay = overlayInner || null;
            this._bindOverlayInput(overlayInner ? (overlayInner.parentElement || overlayInner) : null);
            this._reportedRowsKey = null;
            this._reportResourceRows();
            this._syncResourceOverlay();
            this.render();
        }

        // The template was taken away: the renderer draws the resource labels
        // again, and the overlay it translated is left as it was found.
        public disableResourceTemplate(): void {
            if (!this.config.resourceTemplate) return;
            this.config.resourceTemplate = false;
            this._configGen++;
            if (this._resourceOverlay) this._resourceOverlay.style.transform = '';
            this._resourceOverlay = null;
            this._bindOverlayInput(null);
            this.render();
        }

        // The overlay of the ResourceTemplate sits over the resource column as a
        // sibling of the scroll viewport, not inside it, so the browser would
        // scroll the page under a wheel or a touch pan over it. Its input is
        // forwarded to the viewport instead, so the rows scroll there exactly as
        // they do over the column the renderer draws without a template. Its
        // clicks and right-clicks never reach the surface either, so they are
        // reported from here as the surface reports those of the resource axis.
        private _bindOverlayInput(host: HTMLElement | null): void {
            const prev = this._overlayHost;
            if (prev === host) return;
            if (prev) {
                prev.removeEventListener('wheel', this._onOverlayWheel);
                prev.removeEventListener('touchstart', this._onOverlayTouchStart);
                prev.removeEventListener('touchmove', this._onOverlayTouchMove);
                prev.removeEventListener('touchend', this._onOverlayTouchEnd);
                prev.removeEventListener('touchcancel', this._onOverlayTouchEnd);
                prev.removeEventListener('click', this._onOverlayClick);
                prev.removeEventListener('contextmenu', this._onOverlayContextMenu);
            }
            this._overlayHost = host;
            this._overlayTouch = null;
            if (!host) return;
            host.addEventListener('wheel', this._onOverlayWheel, { passive: false });
            host.addEventListener('touchstart', this._onOverlayTouchStart, { passive: true });
            host.addEventListener('touchmove', this._onOverlayTouchMove, { passive: false });
            host.addEventListener('touchend', this._onOverlayTouchEnd, { passive: true });
            host.addEventListener('touchcancel', this._onOverlayTouchEnd, { passive: true });
            host.addEventListener('click', this._onOverlayClick);
            host.addEventListener('contextmenu', this._onOverlayContextMenu);
        }

        // A click on a row of the overlay raises OnClick (and OnDoubleClick on the
        // second of a pair) with that row, as one on the resource column the
        // renderer draws does. A click with no pointer position (a key pressed on
        // a control of the template) is left to that control.
        private _forwardOverlayClick(e: MouseEvent): void {
            if (this.config.disabled || e.detail === 0) return;
            this._surfaceRect = null;
            const { x, y } = this._eventToCanvas(e);
            const hit = this._pointerHit(x, y);
            this._notifyPointer('OnTimelineClick', e, hit);
            if (this._recordClick(x, y)) {
                this._notifyPointer('OnTimelineDoubleClick', e, hit);
            }
        }

        // The TopStartContent corner covers the corner of the surface, so its
        // clicks never reach the surface: they are reported from here, as the
        // overlay's are, with the corner as the hit area. Only this timeline's own
        // corner counts - not one of a timeline nested inside a template.
        private _forwardCornerClick(e: MouseEvent): void {
            if (!this._isOwnCorner(e)) return;
            this._forwardOverlayClick(e);
        }

        // A right-click on the corner gets what one on the corner the surface
        // draws without a template gets (see handleContextMenu): no browser menu,
        // and nothing reported. A disabled timeline leaves the browser its menu.
        private _suppressCornerMenu(e: MouseEvent): void {
            if (this.config.disabled || !this._isOwnCorner(e)) return;
            e.preventDefault();
            this._hideTooltip();
        }

        // Whether an event happened inside this timeline's own TopStartContent
        // corner - not one of a timeline nested inside a template.
        private _isOwnCorner(e: Event): boolean {
            const target = e.target as Element | null;
            const corner = target && typeof target.closest === 'function' ? target.closest('.bit-rtm-cnr') : null;
            return !!corner && corner.parentElement === this._cornerRoot;
        }

        // A wheel over the overlay: Ctrl/Cmd zooms as it does over the surface,
        // anything else scrolls the viewport (Shift turning a vertical wheel
        // horizontal, as the browser does).
        private _forwardOverlayWheel(e: WheelEvent): void {
            if (e.ctrlKey || e.metaKey) {
                this.handleWheel(e);
                return;
            }
            const unit = e.deltaMode === 1 ? 16 : e.deltaMode === 2 ? this._viewportH : 1;
            let dx = e.deltaX * unit;
            let dy = e.deltaY * unit;
            if (e.shiftKey && !dx) {
                dx = dy;
                dy = 0;
            }
            if (this._scrollViewportBy(dx, dy)) e.preventDefault();
        }

        // A one-finger pan over the overlay drags the viewport along with it.
        private _forwardOverlayTouch(e: TouchEvent): void {
            const last = this._overlayTouch;
            if (!last || e.touches.length !== 1) return;
            const t = e.touches[0];
            this._overlayTouch = { x: t.clientX, y: t.clientY };
            if (this._scrollViewportBy(last.x - t.clientX, last.y - t.clientY) && e.cancelable) {
                e.preventDefault();
            }
        }

        // Scrolls the viewport by a delta in CSS pixels, and says whether it moved:
        // input it cannot take (at an edge) is left to the page, as the browser's
        // own scroll chaining would leave it.
        private _scrollViewportBy(dx: number, dy: number): boolean {
            const w = this.wrapper;
            const left = w.scrollLeft;
            const top = w.scrollTop;
            if (dx) w.scrollLeft = left + dx;
            if (dy) w.scrollTop = top + dy;
            return w.scrollLeft !== left || w.scrollTop !== top;
        }

        // Turns the reports of the visible range on or off, with the handler of
        // OnViewChanged. Turned on, the range in view is reported as it is.
        public setViewReports(enabled: boolean): void {
            this.config.viewReports = enabled;
            if (enabled) this._notifyViewIfChanged();
        }

        public enableTooltipTemplate(): void {
            this.config.tooltipTemplate = true;
            this._configGen++;
        }

        // The template was taken away: hovering shows the built-in tooltip again.
        public disableTooltipTemplate(): void {
            if (!this.config.tooltipTemplate) return;
            this.config.tooltipTemplate = false;
            this._configGen++;
            this._lastHoverId = undefined;
        }

        // Public toggle so the HTML overlay's chevrons can collapse/expand groups.
        public toggleGroup(id: string): void {
            if (!id) return;
            this._toggleGroup(id);
        }

        // Reports the ordered visible rows to .NET (id, name, depth, group state) so
        // the HTML overlay can render one template per row. Every edit, upsert,
        // removal and zoom tick that can change a row height passes here, so the
        // rows are sent only when they differ from the ones sent last: .NET renders
        // every row's template again for each report. The record is dropped where
        // .NET needs them again whatever they are - a new resource list (it maps
        // the rows to the Config's instances) and a template switched back on.
        private _reportResourceRows(): void {
            if (!this.dotNetRef || !this.config.resourceTemplate) return;
            const rows = this._rows.map((r, i) => ({
                id: r.resource.id,
                name: r.resource.name,
                depth: r.depth,
                hasChildren: r.hasChildren,
                collapsed: this._collapsed.has(r.resource.id),
                height: this._rowHeight(i),
                // The group separator above the row, which the overlay leaves
                // room for so its rows stay on the engine's.
                gap: this._rowGap(i)
            }));
            const key = JSON.stringify(rows);
            if (key === this._reportedRowsKey) return;
            this._reportedRowsKey = key;
            this.dotNetRef.invokeMethodAsync('OnResourceRowsChanged', rows)
                .catch((error) => {
                    // Not received, so not what .NET holds: the next report resends.
                    if (this._reportedRowsKey === key) this._reportedRowsKey = null;
                    console.error('BitResourceTimeline rows callback failed:', error);
                });
        }

        // Translates the overlay's inner element to mirror vertical scroll (done in
        // JS so scrolling stays smooth without per-pixel interop).
        private _syncResourceOverlay(): void {
            if (this._resourceOverlay) {
                this._resourceOverlay.style.transform = `translateY(${-this.scrollY}px)`;
            }
        }

        // Virtual horizontal offset (in content pixels) that puts the given time at
        // the center of the content area, clamped to the scrollable extent. Returns
        // null when the time is outside the timeline's range or nothing is laid out.
        private _centerVirtualX(time: number): number | null {
            if (!this._hasTimeRange() || this._pixelsPerMs === 0) return null;
            if (time < this.timeRange.start! || time > this.timeRange.end!) return null;

            const contentX = (time - this.timeRange.start!) * this._pixelsPerMs;
            return Math.max(0, Math.min(contentX - this._visibleWidth / 2, this._virtualScrollMaxX));
        }

        // Scrolls horizontally so the given time is centered in the content area.
        // Returns true if the time is within range and navigation happened.
        public scrollToTime(time: number): boolean {
            const targetVirtual = this._centerVirtualX(time);
            if (targetVirtual === null) return false;

            // Map onto the capped native scrollbar for the smooth scroll.
            const targetScrollLeft = this._scrollScaleX > 0 ? targetVirtual / this._scrollScaleX : 0;
            this.wrapper.scrollTo({ left: targetScrollLeft, behavior: 'smooth' });
            return true;
        }

        // Navigates to the current time. Returns true if "now" is within the
        // timeline's data range (and navigation happened), false otherwise.
        public goToNow(): boolean {
            return this.scrollToTime(Date.now());
        }

        // ---- View continuity across data loads ----

        // Called by every data-load entry point *before* it replaces the data,
        // while the outgoing view can still be read. The first load is where
        // autoScrollToNow applies and where there is nothing to preserve; later
        // loads capture the current view for preserveScrollOnReload. Either way the
        // result is applied by _applyPendingScroll on the next layout.
        private _prepareLoadScroll(): void {
            if (!this._firstLoadDone) {
                this._firstLoadDone = true;
                if (this.config.autoScrollToNow) this._pendingScroll = { centerOnNow: true };
                return;
            }

            if (this.config.preserveScrollOnReload) {
                const anchor = this._captureViewAnchor();
                if (anchor) this._pendingScroll = anchor;
            }
        }

        // What the viewport is showing, described in terms that survive a reload:
        // the time at the left edge of the content area, and the row at the top of
        // it (by id, plus how far into that row the edge falls). A reload that
        // changes the scale, the overall range or the row list invalidates raw
        // pixel offsets, but not these.
        private _captureViewAnchor(): ResourceTimelineViewAnchor | null {
            if (!this._hasTimeRange() || this._pixelsPerMs === 0) return null;

            const anchor = this._captureRowAnchor();
            anchor.leadTime = this.getXToTime(this.config.resourceAxisWidth);
            return anchor;
        }

        // The vertical half of a view anchor: the row at the top of the content area
        // and how far into it the edge falls. Survives a change of row heights, which
        // raw pixel offsets do not. An edge inside a group separator anchors to the
        // row below it, at a negative offset no larger than the separator, which
        // keeps its place whatever the rows above do.
        private _captureRowAnchor(): ResourceTimelineViewAnchor {
            const anchor: ResourceTimelineViewAnchor = { scrollY: this.scrollY, rowId: null, rowOffset: 0, rowHeight: 0 };
            const topRow = this._rowIndexAtContentY(this.scrollY);
            if (topRow >= 0) {
                anchor.rowId = this._rows[topRow].resource.id;
                anchor.rowOffset = this.scrollY - this._rowContentTop(topRow);
                anchor.rowHeight = this._rowHeight(topRow);
            }
            return anchor;
        }

        // Puts the anchored row back at the top of the content area. A row that is
        // gone falls back to the raw vertical offset, which is as close as anything
        // gets once the row is no longer there.
        private _restoreRowAnchor(anchor: ResourceTimelineViewAnchor): void {
            this._setScrollY(this._rowAnchorY(anchor));
        }

        // The vertical offset an anchor stands for now. How far into the row the
        // edge falls is taken as a share of the row's height, so a row that shrank
        // is still the one at the top.
        private _rowAnchorY(anchor: ResourceTimelineViewAnchor): number {
            const index = anchor.rowId !== null ? this._rowIndexById.get(anchor.rowId) : undefined;
            if (index === undefined) return anchor.scrollY;
            const height = this._rowHeight(index);
            const scale = anchor.rowOffset > 0 && anchor.rowHeight > 0 && height !== anchor.rowHeight ? height / anchor.rowHeight : 1;
            return this._rowContentTop(index) + anchor.rowOffset * scale;
        }

        // Holds the row an options change found at the top of the view there, once
        // the rows have their new heights. The scroll position is written only when
        // it has to move, so a change that leaves the rows alone does not touch it.
        // A timeline that was hidden can have been scrolled, or have reloaded, since
        // the anchor was taken: a view scrolled elsewhere is left where it is.
        private _applyPendingRowAnchor(): void {
            const anchor = this._pendingRowAnchor;
            if (!anchor) return;
            this._pendingRowAnchor = null;
            if (anchor.scrollY !== this.scrollY) return;
            const y = this._rowAnchorY(anchor);
            if (Math.abs(y - this.scrollY) > 0.5) this._setScrollY(y);
        }

        // Applies the view queued by _prepareLoadScroll against the layout that has
        // just been computed. Nothing is scheduled in the common case, so this is a
        // single null check on the hot resize path.
        private _applyPendingScroll(): void {
            const pending = this._pendingScroll;
            if (!pending) return;
            this._pendingScroll = null;

            if (pending.centerOnNow) {
                const target = this._centerVirtualX(Date.now());
                // "Now" outside the loaded range leaves nothing to center on; the
                // view simply stays where it started.
                if (target !== null) this._setVirtualScrollX(target);
                return;
            }

            // Anything but the centering is a view _captureViewAnchor took.
            this._restoreViewAnchor(pending as ResourceTimelineViewAnchor);
        }

        // Puts a captured view back: the anchored time returns to the left edge of
        // the content area and the anchored row to the top. A row that the reload
        // removed (or collapsed away) falls back to the raw vertical offset, which
        // is as close as anything gets once the row is gone.
        private _restoreViewAnchor(anchor: ResourceTimelineViewAnchor): void {
            this._setVirtualScrollX((anchor.leadTime! - this.timeRange.start!) * this._pixelsPerMs);
            this._restoreRowAnchor(anchor);
        }

        // Rebuilds the resource hierarchy (children map + roots), seeds the initial
        // collapsed set from resource flags, then flattens to the visible rows.
        // Called whenever the resource list is replaced.
        private _rebuildResourceStructure(): void {
            // .NET maps the reported rows to the new list's instances, so they are
            // reported again even where they look the same (see _reportResourceRows).
            this._reportedRowsKey = null;
            this._dropLabelWidths();
            const childrenById = new Map<string, ResourceTimelineResource[]>();
            const roots: ResourceTimelineResource[] = [];
            const byId = new Map<string, ResourceTimelineResource>();
            for (const r of this.resources) byId.set(r.id, r);

            // A resource whose parent chain loops back on itself is unreachable from
            // any root and would silently vanish from the timeline, so cycle members
            // are promoted to top-level rows instead.
            //
            // Each id is classified once and the result memoized, making this linear
            // overall - walking every resource's chain independently would be
            // quadratic on a deeply nested hierarchy.
            const UNSETTLED = 1, SAFE = 2, CYCLIC = 3;
            const state = new Map<string, number>();

            const classify = (startId: string) => {
                const path: string[] = [];
                let id = startId;
                for (;;) {
                    const s = state.get(id);
                    if (s === UNSETTLED) {
                        // Closed a loop. The cycle is the path from where this id
                        // first appeared; anything before that merely leads into the
                        // cycle and still reaches a row, since cycle members become
                        // roots below.
                        const at = path.indexOf(id);
                        for (let i = 0; i < at; i++) state.set(path[i], SAFE);
                        for (let i = at; i < path.length; i++) state.set(path[i], CYCLIC);
                        return;
                    }
                    if (s === SAFE || s === CYCLIC) break;   // reached settled ground
                    const r = byId.get(id);
                    if (!r) break;
                    state.set(id, UNSETTLED);
                    path.push(id);
                    const pid = r.parentId;
                    if (pid == null || pid === id || !byId.has(pid)) break;
                    id = pid;
                }
                // This whole chain terminates at a root, so none of it is in a cycle.
                for (const p of path) state.set(p, SAFE);
            };

            for (const r of this.resources) {
                if (!state.has(r.id)) classify(r.id);
            }

            let cycles = 0;
            for (const r of this.resources) {
                const pid = r.parentId;
                if (pid != null && pid !== r.id && byId.has(pid) && state.get(r.id) !== CYCLIC) {
                    let arr = childrenById.get(pid);
                    if (!arr) { arr = []; childrenById.set(pid, arr); }
                    arr.push(r);
                } else {
                    if (pid != null && pid !== r.id && byId.has(pid)) cycles++;
                    roots.push(r);
                }
            }
            if (cycles > 0) {
                console.warn(`BitResourceTimeline: ${cycles} resource(s) are in a parentId ` +
                    `cycle and have been treated as top-level rows.`);
            }
            this._childrenById = childrenById;
            this._resourceRoots = roots;
            this._resourceIdSet = new Set(this.resources.map(r => r.id));

            // Seed collapsed state from the resources' initial flags (fresh on every
            // data load; runtime toggles live in _collapsed until the next load).
            this._collapsed = new Set();
            for (const r of this.resources) {
                if (r.collapsed && childrenById.has(r.id)) this._collapsed.add(r.id);
            }

            this._rebuildRows();
        }

        // Flattens the hierarchy into the ordered list of visible rows, skipping the
        // descendants of collapsed groups.
        private _rebuildRows(): void {
            const rows: ResourceTimelineRow[] = [];
            const idIndex = new Map<string, number>();
            // Explicit stack rather than recursion: hierarchy depth comes from host
            // data and is not bounded, so a deep tree could blow the call stack.
            // Roots are pushed in reverse so they pop in input order.
            const stack: { resource: ResourceTimelineResource; depth: number }[] = [];
            for (let i = this._resourceRoots.length - 1; i >= 0; i--) {
                stack.push({ resource: this._resourceRoots[i], depth: 0 });
            }
            while (stack.length) {
                const { resource, depth } = stack.pop()!;
                const kids = this._childrenById.get(resource.id);
                const hasChildren = !!(kids && kids.length);
                idIndex.set(resource.id, rows.length);
                rows.push({ resource, depth, hasChildren });
                if (hasChildren && !this._collapsed.has(resource.id)) {
                    for (let i = kids!.length - 1; i >= 0; i--) {
                        stack.push({ resource: kids![i], depth: depth + 1 });
                    }
                }
            }
            this._rows = rows;
            this._rowIndexById = idIndex;
            this._recomputeRowMetrics();
            this._reportResourceRows();
        }

        // Visible-row index at a surface y (content or resource-axis band), or -1
        // (over a group separator too).
        private _rowAtY(canvasY: number): number {
            const c = this.config;
            if (canvasY < c.timeAxisHeight) return -1;
            return this._rowAtContentY(canvasY - c.timeAxisHeight + this.scrollY);
        }

        // Toggles a group row's collapsed state and re-lays out. Keeps the focused
        // bar's resource resolvable by remapping focus through row ids.
        private _toggleGroup(id: string): void {
            if (this._collapsed.has(id)) this._collapsed.delete(id);
            else this._collapsed.add(id);

            const focusId = (this._focusResource >= 0 && this._focusResource < this._rows.length)
                ? this._rows[this._focusResource].resource.id
                : null;

            this._rebuildRows();
            this._hideTooltip();

            // A collapsed ancestor can hide the focused row; drop focus in that case.
            this._focusResource = focusId != null && this._rowIndexById.has(focusId)
                ? this._rowIndexById.get(focusId)!
                : -1;
            if (this._focusResource < 0) this._focusAlloc = null;

            this._announce(this._text(this._collapsed.has(id) ? 'groupCollapsed' : 'groupExpanded'));
            // Total content height changed, so re-lay out the scroll spacer + repaint.
            this._relayout();
        }

        // Rebuilds the resourceId -> sorted allocations index used for rendering
        // and hit-testing, and records the largest start/end edge (delay) bar
        // durations and widest effective span. Lists are sorted by startTime, but
        // effective start times (startTime minus the start edge) are not monotonic,
        // so scans that early-exit on startTime widen their window by these maxima.
        // `keepLanes` is passed on to _reassignAllLanes.
        private _indexAllocations(keepLanes = false): void {
            // A host may hand back the same allocation objects with different labels,
            // so the measurements taken from them do not survive a re-index.
            this._decorBoxes = new WeakMap();
            this._edgeLabels = new WeakMap();
            this._dropLabelWidths();
            const index = new Map();
            for (const alloc of this.allocations) {
                let row = index.get(alloc.resourceId);
                if (!row) {
                    row = this._newRowIndex();
                    index.set(alloc.resourceId, row);
                }
                row.items.push(alloc);
                this._widenRowBounds(row, alloc);
            }
            this.allocationsByResource = index;
            // Each resource's list inherits global sort order, so it is already
            // sorted by startTime (which the lane assignment relies on).
            this._reassignAllLanes(keepLanes);
            this._recomputeRowMetrics();
            this._reportResourceRows();
        }

        private _newRowIndex(): ResourceTimelineRowIndex {
            return { items: [], maxStartEdgeMs: 0, maxSpanMs: 0, maxCluster: null };
        }

        // Widens a row's cached scan bounds to cover one allocation. These bound
        // how far back a startTime-sorted scan of that row has to look. They are
        // deliberately per row rather than global: one very long allocation (or one
        // with a huge start edge) would otherwise force every scan of every row in
        // the timeline to widen, undoing the binary search entirely.
        private _widenRowBounds(row: ResourceTimelineRowIndex, alloc: ResourceTimelineAllocation): void {
            const startEdge = alloc.startBar && alloc.startBar.duration > 0 ? alloc.startBar.duration : 0;
            const endEdge = alloc.endBar && alloc.endBar.duration > 0 ? alloc.endBar.duration : 0;
            if (startEdge > row.maxStartEdgeMs) row.maxStartEdgeMs = startEdge;
            const span = (alloc.endTime - alloc.startTime) + startEdge + endEdge;
            if (span > row.maxSpanMs) row.maxSpanMs = span;
        }

        // The allocations of one resource row, or an empty row index when it has
        // none. Never returns null, so callers can scan unconditionally.
        private _rowIndexFor(resourceId: string): ResourceTimelineRowIndex {
            return this.allocationsByResource.get(resourceId) || EMPTY_ROW_INDEX;
        }

        // Assigns vertical stacking lanes within one row's startTime-sorted
        // allocation list so bars that overlap in time are drawn apart instead of
        // on top of each other (see the barMargin option). Bars are grouped into
        // clusters (maximal runs of transitively-overlapping bars); within a
        // cluster each bar takes the first lane free at its start time, and every
        // member is recorded in _laneInfo against a shared cluster record so
        // rendering can center the whole stack on the row's center line. Bars that
        // overlap nothing form
        // single-lane clusters and stay centered exactly as before. Touching bars
        // (one ends the instant the next starts) do not count as overlapping.
        //
        // What counts as an overlap is the span each bar *paints* over, not just the
        // time it occupies: with stackOnLabelCollision two bars whose labels, icons
        // or delay bars would collide are stacked as well, which is the only way
        // their text is readable. That span is measured in pixels, so it depends on
        // the current scale (see _paintedSpan and _syncLanesToScale).
        //
        // Each lane also records the tallest explicit per-bar height it holds (0
        // when every bar in it uses the configured default), so _stackOffset can
        // lay lanes out by their real heights, plus the vertical room its bars'
        // labels and icons need above and below them (stackLabelClearance), so
        // neighbouring lanes are spread far enough apart to keep those readable.
        // Only lane membership is decided here - the pixel offsets depend on
        // barHeight/barMargin, which can change via setOptions without reloading
        // data, so they are derived lazily.
        //
        // When `row` is provided, its maxCluster is updated so variable row heights
        // can grow to keep deep stacks inside the row with consistent top/bottom
        // padding.
        //
        // With collapseMatchingEdgeLabels, which edge labels are merged is decided
        // first, since a merged label no longer widens the span its bars paint.
        // The lanes then keep a merged pair on one line, the second bar following
        // the first onto its lane and into its cluster, since the label drawn
        // once beside the first would say nothing about a bar on another line.
        // Only where that cannot be - the lane cap hid the first bar - is the
        // merge undone, before the second bar is placed, so one pass settles it.
        //
        // A bar the lane cap hides claims no room, so it neither holds a cluster
        // open nor pushes its +N marker away from the bars drawn. The marker takes
        // room instead: a cluster with hidden bars closes only where the next bar
        // clears the marker drawn after its last one (see _emitOverflowLabels).
        //
        // With `keep`, a bar that already has a lane stays on it as long as it is
        // free, and the others are placed around those: a window loaded on demand
        // brings bars that start before the ones on screen, and placing them all
        // afresh would move the bars in view to other lanes.
        private _assignStackLanes(list: ResourceTimelineAllocation[], row?: ResourceTimelineRowIndex | null, keep = false): void {
            this._resolveSharedEdgeLabels(list, this._pixelsPerMs, row);

            let clusterStart = 0;
            let clusterMaxEnd = -Infinity;
            let laneEnds: number[] = [];
            let laneHeights: number[] = [];
            let laneDefaults: boolean[] = [];
            let laneAbove: number[] = [];
            let laneBelow: number[] = [];
            // A lower bound on every lane's end time. Kept as a bound rather than
            // the exact minimum so it can be maintained in O(1): it is only ever
            // lowered, and a too-low value merely falls back to the scan below
            // (still correct). When it exceeds the current bar's start time, no
            // lane can be free and the scan is skipped outright - which is exactly
            // the degenerate row of mutually overlapping bars that would otherwise
            // make lane assignment quadratic.
            let laneEndLowerBound = Infinity;

            let clusterMinStart = Infinity;
            // Whether a bar of the cluster needs room of its own in the row.
            let needsRow = false;

            if (row) {
                row.maxCluster = null;
                row.textReachGen = 0;
            }

            const c = this.config;
            const maxLanes = c.maxStackLanes > 0 ? c.maxStackLanes : 0;
            const clearance = c.stackLabelClearance;
            // Scale at which the painted footprint is measured, or 0 to cluster by
            // time alone. There is no scale before the first layout; _syncLanesToScale
            // reassigns once there is one.
            const scale = c.stackOnLabelCollision && this._pixelsPerMs > 0 ? this._pixelsPerMs : 0;
            // Bound on how far back into the row any bar paints. Padded starts are
            // not in the list's (raw) start order, so a cluster may only be closed
            // where no bar still to come could reach back into it. Measured with
            // every start label drawn, so it still bounds a bar whose merge is
            // undone below.
            let maxLead = 0;
            if (scale) {
                for (let i = 0; i < list.length; i++) {
                    const lead = this._paintedSpan(list[i], scale, this._spanScratch, NO_EDGE).lead;
                    if (lead > maxLead) maxLead = lead;
                    // A text of the bar can be moved out before a merged label.
                    const edge = this._edgeLabelState(list[i]);
                    if (edge.before === null || !hasExtraTexts(list[i])) continue;
                    const merged = this._paintedSpan(list[i], scale, this._spanScratch, edge).lead;
                    if (merged > maxLead) maxLead = merged;
                }
            }
            let overflow: ResourceTimelineAllocation[] = [];

            const laneInfo = this._laneInfo;
            // The lanes to keep, by index in the list (-1 for none), and the bars
            // that keep each lane, in the order they come.
            const kept: number[] | null = keep ? [] : null;
            const keepers: number[][] = [];
            if (kept !== null) {
                for (let i = 0; i < list.length; i++) {
                    const info = laneInfo.get(list[i]);
                    const lane = info && !info.overflow ? info.lane : -1;
                    kept.push(lane);
                    if (lane >= 0) (keepers[lane] || (keepers[lane] = [])).push(i);
                }
            }
            // Whether bar `i`, claiming [start, end], leaves a lane to the bars
            // still to come that keep it.
            const clearsKeepers = (lane: number, i: number, end: number): boolean => {
                const queue = keepers[lane];
                if (!queue) return true;
                while (queue.length && queue[0] <= i) queue.shift();
                for (const j of queue) {
                    if (list[j].startTime - maxLead >= end) return true;
                    if (this._claimedStart(list[j], scale) < end) return false;
                }
                return true;
            };
            // Drops the lanes no bar of the cluster ended up on, which only keeping
            // lanes can leave behind.
            const dropEmptyLanes = (endIndex: number) => {
                if (laneEnds.indexOf(-Infinity) < 0) return;
                const to: number[] = [];
                let count = 0;
                for (let lane = 0; lane < laneEnds.length; lane++) {
                    to.push(count);
                    if (laneEnds[lane] !== -Infinity) count++;
                }
                const used = (_: unknown, lane: number) => laneEnds[lane] !== -Infinity;
                for (let j = clusterStart; j < endIndex; j++) {
                    const info = laneInfo.get(list[j]);
                    if (info && !info.overflow) info.lane = to[info.lane];
                }
                laneHeights = laneHeights.filter(used);
                laneDefaults = laneDefaults.filter(used);
                laneAbove = laneAbove.filter(used);
                laneBelow = laneBelow.filter(used);
            };
            const closeCluster = (endIndex: number) => {
                if (kept !== null) dropEmptyLanes(endIndex);
                const cluster: ResourceTimelineCluster = {
                    laneHeights, laneDefaults, laneAbove, laneBelow, rowAbove: 0, rowBelow: 0, offsets: null, key: null,
                    overflow, leadStart: clusterMinStart, trailEnd: clusterMaxEnd
                };
                for (let j = clusterStart; j < endIndex; j++) {
                    const info = laneInfo.get(list[j]);
                    if (!info) continue;
                    info.cluster = cluster;
                    if (!needsRow || info.overflow) continue;
                    const box = this._decorationBox(list[j]);
                    if (info.lane === 0) cluster.rowAbove = Math.max(cluster.rowAbove, box.rowAbove);
                    if (info.lane === laneHeights.length - 1) cluster.rowBelow = Math.max(cluster.rowBelow, box.rowBelow);
                }
                if (row && laneHeights.length
                    && this._clusterRowHeight(cluster) > this._clusterRowHeight(row.maxCluster)) {
                    row.maxCluster = cluster;
                }
                overflow = [];
                needsRow = false;
            };

            for (let i = 0; i < list.length; i++) {
                const alloc = list[i];
                // Both ends of the interval this bar claims: its time span widened by
                // everything painted around it. With no padding these are its own
                // start and end times, and the layout is purely time-based.
                let start = this._claimedStart(alloc, scale);
                // The lane of the bar before, when this bar shares its end label
                // and can follow it there (see above).
                let pairLane = -1;
                if (i > 0 && this._edgeLabelState(list[i - 1]).shareEnd) {
                    const before = list[i - 1];
                    const info = laneInfo.get(before)!;
                    if (!info.overflow && laneEnds[info.lane] <= start) {
                        pairLane = info.lane;
                    } else {
                        // The cap hid the bar before, or (a rounding apart) the
                        // pair does not fit side by side: both labels come back.
                        // The bar before was the last one placed, so its own
                        // claim simply grows by its label.
                        this._unshareEdgeLabels(before, alloc);
                        const beforeEnd = before.endTime + (scale ? this._paintedSpan(before, scale, this._spanScratch, NO_EDGE).trail : 0);
                        if (!info.overflow) {
                            if (beforeEnd > laneEnds[info.lane]) laneEnds[info.lane] = beforeEnd;
                            if (beforeEnd > clusterMaxEnd) clusterMaxEnd = beforeEnd;
                        }
                        start = this._claimedStart(alloc, scale);
                    }
                }
                const end = Math.max(alloc.endTime + (scale ? this._paintedSpan(alloc, scale, this._spanScratch, this._edgeLabelState(alloc)).trail : 0), start);
                const markerRoom = scale && overflow.length
                    ? (this._overflowMarkerWidth(overflow.length) + c.barLabelGap) / scale
                    : 0;
                if (i > clusterStart && pairLane < 0 && alloc.startTime - maxLead >= clusterMaxEnd + markerRoom) {
                    closeCluster(i);
                    clusterStart = i;
                    laneEnds = [];
                    laneHeights = [];
                    laneDefaults = [];
                    laneAbove = [];
                    laneBelow = [];
                    laneEndLowerBound = Infinity;
                    clusterMaxEnd = -Infinity;
                    clusterMinStart = Infinity;
                }
                let lane;
                if (pairLane >= 0) {
                    lane = pairLane;
                } else if (kept !== null) {
                    lane = kept[i];
                    if (lane < 0 || (lane < laneEnds.length && laneEnds[lane] > start)) {
                        lane = 0;
                        while ((lane < laneEnds.length && laneEnds[lane] > start) || !clearsKeepers(lane, i, end)) lane++;
                    }
                } else if (laneEndLowerBound > start) {
                    lane = laneEnds.length;
                } else {
                    lane = 0;
                    while (lane < laneEnds.length && laneEnds[lane] > start) lane++;
                }
                if (maxLanes > 0 && lane >= maxLanes) {
                    overflow.push(alloc);
                    laneInfo.set(alloc, { cluster: null, lane: -1, overflow: true });
                    continue;
                }
                while (lane > laneEnds.length) {
                    laneEnds.push(-Infinity);
                    laneHeights.push(0);
                    laneDefaults.push(false);
                    laneAbove.push(0);
                    laneBelow.push(0);
                }
                const height = alloc.height && alloc.height > 0 ? alloc.height : 0;
                const clear = clearance ? this._decorationBox(alloc) : NO_CLEARANCE;
                if (lane === laneEnds.length) {
                    laneEnds.push(end);
                    laneHeights.push(height);
                    laneDefaults.push(height === 0);
                    laneAbove.push(clear.above);
                    laneBelow.push(clear.below);
                } else {
                    laneEnds[lane] = end;
                    if (height > laneHeights[lane]) laneHeights[lane] = height;
                    if (height === 0) laneDefaults[lane] = true;
                    if (clear.above > laneAbove[lane]) laneAbove[lane] = clear.above;
                    if (clear.below > laneBelow[lane]) laneBelow[lane] = clear.below;
                }
                if (clearance && !needsRow) {
                    const room = this._decorationBox(alloc);
                    needsRow = room.rowAbove > 0 || room.rowBelow > 0;
                }
                if (end < laneEndLowerBound) laneEndLowerBound = end;
                laneInfo.set(alloc, { cluster: null, lane });
                if (end > clusterMaxEnd) clusterMaxEnd = end;
                if (start < clusterMinStart) clusterMinStart = start;
            }
            closeCluster(list.length);
        }

        // Label gap, line height and default icon box, as the decoration layout
        // uses them. The line height is derived from the pixel size in the
        // configured font shorthand: measuring each label's real ascent/descent
        // would tie a whole row's height to the text of individual bars.
        private _labelMetrics(): ResourceTimelineLabelMetrics {
            let metrics = this._labelMetricsCache;
            if (metrics === null || metrics.gen !== this._decorGen) {
                const c = this.config;
                const fontSize = fontPxSize(c.barLabelFont || '') ?? DEFAULT_LABEL_FONT_SIZE;
                metrics = this._labelMetricsCache = {
                    gen: this._decorGen,
                    gap: c.barLabelGap,
                    fontSize,
                    lineHeight: Math.ceil(fontSize * LABEL_LINE_HEIGHT_RATIO),
                    iconSize: c.barIconSize
                };
            }
            return metrics;
        }

        // Drawn width of one bar label, in `font` or else the configured bar-label
        // font. Widths are cached by text (and font) until the next data load: a row of
        // bars is measured once per load, not once per frame, and labels repeat across
        // bars.
        private _labelWidth(text: string, font?: string | null): number {
            let widths = this._labelWidths;
            if (this._labelWidthsGen !== this._decorGen) {
                this._labelWidthsGen = this._decorGen;
                this._dropLabelWidths();
                this._fontProbes = null;
                widths = null;
            }
            if (widths === null) widths = this._labelWidths = new Map();
            const key = font ? font + '\u0000' + text : text;
            let width = widths.get(key);
            if (width === undefined) {
                const drawn = font || this.config.barLabelFont;
                width = this._measureText(text, drawn);
                widths.set(key, width);
                if (width > 0) this._probeFont(drawn, text, width);
            }
            return width;
        }

        // Keeps the first text measured in each font, and the first beyond Latin, to
        // tell a font that has loaded since by (see _fontsChanged).
        private _probeFont(font: string, text: string, width: number): void {
            const probes = this._fontProbes || (this._fontProbes = new Map());
            const key = (/[^\u0000-\u024F]/.test(text) ? '1' : '0') + font;
            if (probes.size < MAX_FONT_PROBES && !probes.has(key)) probes.set(key, { font, text, width });
        }

        // The scale the labels are measured at: 1 for the canvas renderer, whose text
        // is laid out as the measuring context lays it out, and the one of the screen
        // for the HTML and the SVG renderer, since a browser that rounds the width of
        // each letter to whole pixels rounds it to those of the screen.
        private _currentLabelScale(): number {
            if (String(this.config.renderer || 'canvas').toLowerCase() === 'canvas') return 1;
            return window.devicePixelRatio || 1;
        }

        // Width of a text as the renderer draws it in `font`. The context is shared by
        // every label, so the font is set per measurement.
        private _measureText(text: string, font: string): number {
            const ctx = this._measureCtx;
            const scale = this._labelScale;
            const scaled = scale === 1 ? null : scaledFont(font, scale);
            ctx.font = scaled || font;
            const width = ctx.measureText(text).width;
            return scaled ? width / scale : width;
        }

        // Forgets the measured widths as new data comes in, which would otherwise pile
        // up under names and labels that change with every load.
        private _dropLabelWidths(): void {
            this._labelWidths = null;
            this._fittedLabels = null;
        }

        // `text` as it is drawn in `font`: whole where that takes no more than `room`
        // pixels, or else its start and an ellipsis within `cutRoom` pixels, or null
        // when not even one letter fits before the ellipsis. The answers are kept, so
        // names are fitted again when the column is resized rather than on every
        // frame.
        private _fitLabel(text: string, font: string, room: number, cutRoom: number = room): string | null {
            if (!text || this._labelWidth(text, font) <= room) return text;

            const fitted = this._fittedLabels || (this._fittedLabels = new Map());
            const key = room + '|' + cutRoom + '|' + font + '\u0000' + text;
            const known = fitted.get(key);
            if (known !== undefined) return known;

            // White space the page collapses, or that nothing follows, is no text to
            // shorten.
            const shown = text.replace(/[ \t\r\n\f]+/g, ' ').trim();
            let best: string | null = null;
            if (!shown || this._measureText(shown, font) <= room) {
                best = shown;
            } else {
                // Between characters as they are read, so none is cut in half.
                const letters = splitGraphemes(shown);
                let lo = 1;
                let hi = letters.length - 1;
                while (lo <= hi) {
                    const mid = (lo + hi) >> 1;
                    const start = letters.slice(0, mid).join('').trimEnd();
                    // The engine draws left to right, which would put the ellipsis at
                    // the start of a right-to-left part it follows.
                    const candidate = start + (RTL_ENDING.test(start) ? '…' + RTL_MARK : '…');
                    if (this._measureText(candidate, font) <= cutRoom) {
                        best = candidate;
                        lo = mid + 1;
                    } else {
                        hi = mid - 1;
                    }
                }
            }
            if (fitted.size >= MAX_FITTED_LABELS) fitted.clear();
            fitted.set(key, best);
            return best;
        }

        // The font a bar text is drawn and measured in: its own, or null for the
        // bar-label font when it has none or one the canvas cannot parse. Such a
        // font is ignored by the assignment to ctx.font, which would leave the
        // font the context last held in force - another label's, or the axis's.
        // Checked once per font, by assigning it over the bar-label font.
        private _textFont(t: ResourceTimelineBarText): string | null {
            const font = t.font;
            if (!font) return null;
            return this._resolvedFontPx(font) === false ? null : font;
        }

        // A bar text's own font as the canvas resolves it: false when the canvas
        // cannot parse it, else its effective size in px, or null when that cannot
        // be read. The canvas serializes the font it was handed with its size
        // computed to px whatever unit the shorthand gave it (pt, em, rem, %, a
        // keyword), so the size is read back off ctx.font; a px size in the font
        // itself is taken as written. Resolved once per font.
        private _resolvedFontPx(font: string): number | null | false {
            let fonts = this._validFonts;
            if (fonts === null || this._validFontsGen !== this._decorGen) {
                fonts = this._validFonts = new Map();
                this._validFontsGen = this._decorGen;
            }
            let resolved = fonts.get(font);
            if (resolved === undefined) {
                const ctx = this._measureCtx;
                ctx.font = this.config.barLabelFont;
                const before = ctx.font;
                ctx.font = font;
                const after = ctx.font;
                resolved = after === before ? false : (fontPxSize(font) ?? fontPxSize(after));
                fonts.set(font, resolved);
            }
            return resolved;
        }

        // Drawn width of a bar text, in its own font.
        private _textWidth(t: ResourceTimelineBarText): number {
            return this._labelWidth(String(t.text), this._textFont(t));
        }

        // Line height of a bar text: that of the bar-label font, or of its own
        // font's effective size in px, in whatever unit the font gives it (a font
        // the canvas cannot parse, or whose size it does not resolve, keeps the
        // bar-label font's).
        private _textLineHeight(t: ResourceTimelineBarText, metrics: { lineHeight: number }): number {
            const font = t.font;
            if (!font) return metrics.lineHeight;
            const size = this._resolvedFontPx(font);
            return typeof size === 'number' ? Math.ceil(size * LABEL_LINE_HEIGHT_RATIO) : metrics.lineHeight;
        }

        // Font size of a bar text in px, resolved the way its line height is.
        private _textFontSize(t: ResourceTimelineBarText, metrics: { fontSize: number }): number {
            const size = t.font ? this._resolvedFontPx(t.font) : null;
            return typeof size === 'number' ? size : metrics.fontSize;
        }

        // Pixel extents of one bar's decorations, mirroring how
        // _buildBarDecorations lays them out: how far they reach beyond each edge of
        // the bar (`above`/`below`/`left`/`right`) and how wide the ones centered on
        // the bar are (`width`). All are independent of the zoom, so they are cached
        // per allocation, until an edit changes its times - measuring text once per
        // bar per frame is not affordable.
        //
        // Icons are measured by their box rather than their loaded, aspect-fitted
        // size, so the geometry does not shift as images arrive.
        //
        // The box counts every edge label as drawn beside its bar; which ones
        // collapseMatchingEdgeLabels draws elsewhere changes with the zoom, so that
        // is taken off it where it is read (_paintedSpan), from the icon runs kept
        // apart for it (`startIcons`/`endIcons`).
        private _decorationBox(alloc: ResourceTimelineAllocation): ResourceTimelineDecorationBox {
            let box = this._decorBoxes.get(alloc);
            if (box === undefined || box.gen !== this._decorGen || box.startTime !== alloc.startTime || box.endTime !== alloc.endTime) {
                box = this._measureDecorations(alloc);
                box.gen = this._decorGen;
                this._decorBoxes.set(alloc, box);
            }
            return box;
        }

        private _measureDecorations(alloc: ResourceTimelineAllocation): ResourceTimelineDecorationBox {
            const c = this.config;
            const metrics = this._labelMetrics();
            const gap = metrics.gap;
            const barHeight = alloc.height && alloc.height > 0 ? alloc.height : c.barHeight;
            // Label widths are only needed to decide whether decorations collide
            // horizontally; without that, the text is never measured.
            const measure = c.stackOnLabelCollision;

            // Running distance from the bar edge to where the next stacked item on
            // that side is drawn, tracking the aboveY/belowY walk in the layout.
            let aboveRun = gap;
            let belowRun = gap;
            // How far the icons drawn on the bar reach past its top and bottom, the
            // inside ones stacked from the opposite edge.
            let onBarAbove = 0;
            let onBarBelow = 0;
            let insideAboveRun = 0;
            let insideBelowRun = 0;
            let above = 0;
            let below = 0;
            let left = 0;
            let right = 0;
            // Tallest and widest decoration centered on the bar. Anything taller
            // than the bar spills evenly above and below it; anything wider than the
            // bar overhangs both its ends.
            let centerHeight = 0;
            let centerWidth = 0;
            let centerGroup = 0;
            let startIconHeight = 0;
            let endIconHeight = 0;

            const start = barText(alloc, 'start');
            const end = barText(alloc, 'end');
            if (start !== null) centerHeight = this._textLineHeight(start, metrics);
            if (end !== null) centerHeight = Math.max(centerHeight, this._textLineHeight(end, metrics));

            if (alloc.icons) {
                for (const icon of alloc.icons) {
                    if (!icon || !icon.source) continue;
                    const size = icon.size && icon.size > 0 ? icon.size : metrics.iconSize;
                    const pos = String(icon.position || 'start').toLowerCase();
                    if (icon.inside) {
                        // Placed against the matching inner edge, so only the part
                        // that does not fit inside the bar needs room.
                        if (pos === 'above') below = Math.max(below, gap + size - barHeight);
                        else if (pos === 'below') above = Math.max(above, gap + size - barHeight);
                        else centerHeight = Math.max(centerHeight, size);
                        centerWidth = Math.max(centerWidth, size);
                        if (pos === 'above') {
                            insideAboveRun += gap + size;
                            onBarBelow = Math.max(onBarBelow, insideAboveRun - barHeight);
                        } else if (pos === 'below') {
                            insideBelowRun += gap + size;
                            onBarAbove = Math.max(onBarAbove, insideBelowRun - barHeight);
                        } else {
                            onBarAbove = Math.max(onBarAbove, (size - barHeight) / 2);
                            onBarBelow = Math.max(onBarBelow, (size - barHeight) / 2);
                        }
                    } else if (pos === 'above') {
                        above = Math.max(above, aboveRun + size);
                        aboveRun += size + gap;
                        centerWidth = Math.max(centerWidth, size);
                    } else if (pos === 'below') {
                        below = Math.max(below, belowRun + size);
                        belowRun += size + gap;
                        centerWidth = Math.max(centerWidth, size);
                    } else if (pos === 'center') {
                        centerHeight = Math.max(centerHeight, size);
                        centerGroup += centerGroup === 0 ? size : gap + size;
                        onBarAbove = Math.max(onBarAbove, (size - barHeight) / 2);
                        onBarBelow = Math.max(onBarBelow, (size - barHeight) / 2);
                    } else if (pos === 'end') {
                        centerHeight = Math.max(centerHeight, size);
                        endIconHeight = Math.max(endIconHeight, size);
                        right += gap + size;
                    } else {
                        centerHeight = Math.max(centerHeight, size);
                        startIconHeight = Math.max(startIconHeight, size);
                        left += gap + size;
                    }
                }
            }

            // The texts alwaysShowBarTexts draws clear the icons on the bar too (see
            // _buildBarDecorations).
            if (c.alwaysShowBarTexts) {
                aboveRun = Math.max(aboveRun, onBarAbove + gap);
                belowRun = Math.max(belowRun, onBarBelow + gap);
            }

            // The texts around the sections, on the line nearest the bar; the bar's
            // own ones keep to the next one with stackOnLabelCollision, and share it
            // without - or without stackLabelClearance, when nothing keeps room for a
            // second line. The room of the corner and placed texts of the bar is that
            // of its own line. A section outside its bar has no texts to draw.
            let sectionAbove = 0;
            let sectionBelow = 0;
            let bareAbove = gap;
            let bareBelow = gap;
            let growsAbove = false;
            let growsBelow = false;
            if (hasExtraTexts(alloc)) {
                const extras = extraTexts(alloc).filter(e => e.section === null || this._sectionSpan(alloc, e.section) !== null);
                // The tallest text on the center line, beside the bar.
                let beside = Math.max(start !== null ? this._textLineHeight(start, metrics) : 0,
                    end !== null ? this._textLineHeight(end, metrics) : 0);
                for (const { t, section, side } of extras) {
                    const height = this._textLineHeight(t, metrics);
                    if (side === 'start' || side === 'end') beside = Math.max(beside, height);
                    else if (section === null) continue;
                    else if (side === 'top') sectionAbove = Math.max(sectionAbove, height);
                    else sectionBelow = Math.max(sectionBelow, height);
                }
                centerHeight = Math.max(centerHeight, beside);
                // These texts can reach past the ends of the bar, over the ones beside
                // it, which on a thin bar are higher than it: the lines move out until
                // the two share no more than their blank leading.
                const clear = (beside - barHeight) / 2 - textLeading(metrics);
                if (beside > 0 && extras.some(e => e.side === 'top')) {
                    growsAbove = clear > aboveRun;
                    aboveRun = Math.max(aboveRun, clear);
                    bareAbove = Math.max(bareAbove, clear);
                }
                if (beside > 0 && extras.some(e => e.side === 'bottom')) {
                    growsBelow = clear > belowRun;
                    belowRun = Math.max(belowRun, clear);
                    bareBelow = Math.max(bareBelow, clear);
                }
                if (sectionAbove > 0) above = Math.max(above, aboveRun + sectionAbove);
                if (sectionBelow > 0) below = Math.max(below, belowRun + sectionBelow);
                if (!c.stackOnLabelCollision || !c.stackLabelClearance) sectionAbove = sectionBelow = 0;
                aboveRun += sectionAbove;
                belowRun += sectionBelow;
                bareAbove += sectionAbove;
                bareBelow += sectionBelow;
                const own = (side: 'top' | 'bottom') => extras.some(e => e.section === null && e.side === side)
                    || BAR_TEXT_LABEL_ORDER.some(p => textSide(p) === side && barText(alloc, p) !== null);
                if (sectionAbove > 0 && own('top')) growsAbove = true;
                if (sectionBelow > 0 && own('bottom')) growsBelow = true;
                for (const { t, section, side } of extras) {
                    if (section !== null) continue;
                    if (side === 'top') above = Math.max(above, aboveRun + this._textLineHeight(t, metrics));
                    else if (side === 'bottom') below = Math.max(below, belowRun + this._textLineHeight(t, metrics));
                }
            }

            // The top texts share one line above the bar, past the icons there,
            // and the bottom ones one below it: the tallest of each sets its
            // height. Their widths count where they reach past the bar: the
            // centered ones as wide as they are, the ones aligned with an edge
            // past the other edge.
            let startAligned = 0;
            let endAligned = 0;
            if (alloc.texts) {
                for (const position of BAR_TEXT_LABEL_ORDER) {
                    if (position === 'start' || position === 'end') continue;
                    const t = barText(alloc, position);
                    if (t === null) continue;
                    const height = this._textLineHeight(t, metrics);
                    if (position === 'topStart' || position === 'topCenter' || position === 'topEnd') {
                        above = Math.max(above, aboveRun + height);
                    } else {
                        below = Math.max(below, belowRun + height);
                    }
                    if (!measure) continue;
                    const width = this._textWidth(t);
                    if (position === 'topCenter' || position === 'bottomCenter') centerWidth = Math.max(centerWidth, width);
                    else if (position === 'topStart' || position === 'bottomStart') startAligned = Math.max(startAligned, width);
                    else endAligned = Math.max(endAligned, width);
                }
            }
            const startIcons = left;
            const endIcons = right;
            if (start !== null && measure) left += gap + this._textWidth(start);
            if (end !== null && measure) right += gap + this._textWidth(end);

            const spill = (centerHeight - barHeight) / 2;
            above = Math.max(0, above, spill);
            below = Math.max(0, below, spill);
            return {
                // Stamped by _decorationBox; declared here so every box has one shape.
                gen: 0,
                startTime: alloc.startTime,
                endTime: alloc.endTime,
                above,
                below,
                left,
                right,
                width: Math.max(centerWidth, centerGroup),
                startIcons,
                endIcons,
                startIconHeight,
                endIconHeight,
                aboveRun,
                belowRun,
                bareAbove,
                bareBelow,
                sectionAbove,
                sectionBelow,
                rowAbove: growsAbove ? above : 0,
                rowBelow: growsBelow ? below : 0,
                centerIcons: centerGroup,
                startAligned,
                endAligned
            };
        }

        // The span a bar actually paints over, as the time it reaches before its
        // start (`lead`) and past its end (`trail`) at the given scale in pixels per
        // ms. Its delay bars always count; its labels and icons count only at a zoom
        // where they are drawn at all, which is what keeps a zoomed-out row from
        // stacking every bar in it. Under alwaysShowBarTexts the texts are drawn at
        // every zoom, so they always count, set apart from each other the way they
        // are drawn (see _arrangeTexts). A start label the bar before draws, or an end
        // label shared with the bar after (see `edge`), takes no room beside the
        // bar: counting it would push the pair apart by itself. Written into `out`
        // to keep the lane pass allocation-free.
        private _paintedSpan(alloc: ResourceTimelineAllocation, scale: number, out: ResourceTimelineSpan, edge: ResourceTimelineEdgeLabels): ResourceTimelineSpan {
            const startEdge = alloc.startBar && alloc.startBar.duration > 0 ? alloc.startBar.duration : 0;
            const endEdge = alloc.endBar && alloc.endBar.duration > 0 ? alloc.endBar.duration : 0;
            out.lead = startEdge;
            out.trail = endEdge;

            const width = (alloc.endTime - alloc.startTime) * scale;
            const carries = this._carriesLabels(alloc, scale);
            if (this.config.alwaysShowBarTexts && hasBarTexts(alloc)) {
                const texts = this._arrangeTexts(alloc, scale, carries, edge);
                if (hasExtraTexts(alloc)) {
                    const icons = carries ? this._decorationBox(alloc) : null;
                    this._layExtraTexts(alloc, scale, carries, edge, this._lineTextBoxes, 'push',
                        icons ? icons.startIcons : 0, icons ? icons.endIcons : 0, null, texts);
                }
                out.lead = Math.max(out.lead, texts.lead / scale);
                // Clearly wider than the label gap a text keeps from its own bar,
                // so the texts of the next bar on the lane do not read as this
                // one's.
                if (texts.trail > 0) {
                    const metrics = this._labelMetrics();
                    out.trail = Math.max(out.trail, (texts.trail + Math.max(metrics.gap, metrics.fontSize)) / scale);
                }
            }
            if (!carries) return out;

            const box = this._decorationBox(alloc);
            const overhang = Math.max(0, (box.width - width) / 2) / scale;
            const left = edge.hideStart ? box.startIcons : box.left;
            const right = edge.shareEnd ? box.endIcons : box.right;
            // A text aligned with one edge of the bar reaches past the other one
            // once it is wider than the bar.
            const leadText = Math.max(0, box.endAligned - width) / scale;
            const trailText = Math.max(0, box.startAligned - width) / scale;
            out.lead = Math.max(out.lead, startEdge + left / scale, overhang, leadText);
            // The end icons and text are drawn past the bar as minBarWidth widens it.
            const drawnEnd = right > 0 ? Math.max(endEdge, (this.config.minBarWidth - width) / scale) : endEdge;
            out.trail = Math.max(out.trail, drawnEnd + right / scale, overhang, trailText);
            if (!this.config.alwaysShowBarTexts && hasExtraTexts(alloc)) {
                const reach = { lead: 0, trail: 0 };
                this._lineTextBoxes.length = 0;
                this._layExtraTexts(alloc, scale, true, edge, this._lineTextBoxes, 'claim', box.startIcons, box.endIcons, null, reach);
                out.lead = Math.max(out.lead, reach.lead / scale);
                // With the label gap, so the next bar's texts do not read on from them.
                if (reach.trail > 0) out.trail = Math.max(out.trail, (reach.trail + this.config.barLabelGap) / scale);
            }
            return out;
        }

        // Sets the texts of one bar apart from each other when alwaysShowBarTexts
        // draws all of them on a bar too narrow for that: the centered ones stay on
        // the bar, the start ones move out before what is in their way and the end
        // ones past it. The lane pass takes the room a bar claims from here and the
        // scene the place of each text, so what is drawn fits what was claimed.
        // Worked out relative to the bar's top start corner, at the given scale in
        // pixels per ms; without `withIcons` the bar's icons are not drawn and take
        // no room. The scene passes the `anchors` it draws the top and bottom texts
        // at, which stickyBarLabels may have moved along the bar, with the room the
        // icons take as drawn, and has the texts' own offsets counted. The lane pass
        // passes none: it goes by the anchors the texts have on a bar wholly in view
        // and by the boxes of the icons, and leaves the offsets out, as they move the
        // drawing alone. An image that does not fill its box, or is not loaded yet,
        // has the top and bottom texts drawn nearer the bar than its box would, so
        // the lane pass counts them over all of that way. The result is reused by
        // the next call.
        private _arrangeTexts(alloc: ResourceTimelineAllocation, scale: number, withIcons: boolean, edge: ResourceTimelineEdgeLabels,
            anchors: ResourceTimelineTextAnchors | null = null): ResourceTimelineTextArrangement {
            const out = this._arrangeScratch || (this._arrangeScratch = {
                lead: 0, trail: 0, topStart: 0, topEnd: 0, bottomStart: 0, bottomEnd: 0, start: 0, end: 0
            });
            out.lead = out.trail = 0;
            const boxes = this._lineTextBoxes;
            boxes.length = 0;
            const c = this.config;
            const gap = c.barLabelGap;
            const width = (alloc.endTime - alloc.startTime) * scale;
            const startEdge = alloc.startBar && alloc.startBar.duration > 0 ? alloc.startBar.duration * scale : 0;
            const endEdge = alloc.endBar && alloc.endBar.duration > 0 ? alloc.endBar.duration * scale : 0;
            // Where the bar is drawn to, which minBarWidth may widen.
            const drawnEnd = Math.max(width + endEdge, c.minBarWidth);
            const offsets = anchors !== null;
            const height = alloc.height && alloc.height > 0 ? alloc.height : c.barHeight;
            const box = anchors !== null ? anchors : withIcons ? this._decorationBox(alloc) : null;
            // The scene draws the lines of a bar with extra texts where they are here,
            // whatever its images (see _buildBarDecorations), so those have no slack.
            const extras = hasExtraTexts(alloc);
            const lines = box === null && extras ? this._decorationBox(alloc) : null;
            const above = -(box !== null ? box.aboveRun : lines !== null ? lines.bareAbove : gap);
            const below = height + (box !== null ? box.belowRun : lines !== null ? lines.bareBelow : gap);
            const middle = height / 2;
            const aboveSlack = offsets || extras ? 0 : -above - gap;
            const belowSlack = offsets || extras ? 0 : below - height - gap;

            // The icons beside the bar come first: one a good deal higher than the
            // bar reaches the lines of the texts above and below it.
            if (box !== null && box.startIcons > 0) {
                boxes.push(-startEdge - box.startIcons, -startEdge - gap, middle - box.startIconHeight / 2, middle + box.startIconHeight / 2);
            }
            if (box !== null && box.endIcons > 0) {
                boxes.push(drawnEnd + gap, drawnEnd + box.endIcons, middle - box.endIconHeight / 2, middle + box.endIconHeight / 2);
            }

            this._arrangeText(out, boxes, barText(alloc, 'topCenter'), width, anchors ? anchors.topCenter : width / 2, above, 'center', 'bottom', offsets, 0, aboveSlack);
            out.topStart = this._arrangeText(out, boxes, barText(alloc, 'topStart'), width, anchors ? anchors.topStart : 0, above, 'left', 'bottom', offsets, -1, aboveSlack);
            out.topEnd = this._arrangeText(out, boxes, barText(alloc, 'topEnd'), width, anchors ? anchors.topEnd : width, above, 'right', 'bottom', offsets, 1, aboveSlack);
            this._arrangeText(out, boxes, barText(alloc, 'bottomCenter'), width, anchors ? anchors.bottomCenter : width / 2, below, 'center', 'top', offsets, 0, belowSlack);
            out.bottomStart = this._arrangeText(out, boxes, barText(alloc, 'bottomStart'), width, anchors ? anchors.bottomStart : 0, below, 'left', 'top', offsets, -1, belowSlack);
            out.bottomEnd = this._arrangeText(out, boxes, barText(alloc, 'bottomEnd'), width, anchors ? anchors.bottomEnd : width, below, 'right', 'top', offsets, 1, belowSlack);
            const startX = -startEdge - (box !== null ? box.startIcons : 0) - gap;
            const endX = drawnEnd + (box !== null ? box.endIcons : 0) + gap;
            out.start = this._arrangeText(out, boxes, edge.hideStart ? null : barText(alloc, 'start'), width, startX, middle, 'right', 'middle', offsets, -1);
            out.end = this._arrangeText(out, boxes, edge.shareEnd ? null : barText(alloc, 'end'), width, endX, middle, 'left', 'middle', offsets, 1);
            return out;
        }

        // Puts one text of a bar beside the ones of `boxes` - the icons and texts
        // arranged so far, as left, right, top, bottom runs - moving it in
        // `direction` from its anchor until it clears them by the label gap, and
        // returns how far that is. Texts of neighbouring lines may share the blank
        // leading between them. The text's own offsets count only with `offsets`,
        // and `slack` is how much nearer the bar than `y` it may come to be drawn.
        private _arrangeText(out: ResourceTimelineTextArrangement, boxes: number[], t: ResourceTimelineBarText | null, barWidth: number,
            x: number, y: number, align: 'left' | 'center' | 'right', baseline: 'top' | 'middle' | 'bottom', offsets: boolean, direction: -1 | 0 | 1, slack = 0): number {
            if (t === null) return 0;
            const metrics = this._labelMetrics();
            const gap = metrics.gap;
            const width = this._textWidth(t);
            const height = this._textLineHeight(t, metrics);
            const leading = textLeading(metrics);
            const anchor = this._textLeft(t, x, align) - (offsets ? 0 : t.offsetX || 0);
            const lineTop = y + (offsets ? t.offsetY || 0 : 0) - (baseline === 'bottom' ? height : baseline === 'middle' ? height / 2 : 0);
            const top = baseline === 'top' ? lineTop - slack : lineTop;
            const bottom = lineTop + height + (baseline === 'bottom' ? slack : 0);
            let left = anchor;
            // Each move clears at least one box for good, so there are no more
            // moves than boxes.
            for (let moved = direction !== 0; moved;) {
                moved = false;
                for (let i = 0; i < boxes.length; i += 4) {
                    if (top + leading >= boxes[i + 3] || boxes[i + 2] + leading >= bottom) continue;
                    if (left >= boxes[i + 1] + gap - TEXT_TOLERANCE || left + width <= boxes[i] - gap + TEXT_TOLERANCE) continue;
                    left = direction < 0 ? boxes[i] - gap - width : boxes[i + 1] + gap;
                    moved = true;
                }
            }
            boxes.push(left, left + width, top, bottom);
            out.lead = Math.max(out.lead, -left);
            out.trail = Math.max(out.trail, left + width - barWidth);
            return left - anchor;
        }

        // Where a bar's claim on its lane starts, at the given scale (0 for its
        // time alone), with its start label drawn as collapseMatchingEdgeLabels
        // has it now.
        private _claimedStart(alloc: ResourceTimelineAllocation, scale: number): number {
            if (!scale) return alloc.startTime;
            return alloc.startTime - this._paintedSpan(alloc, scale, this._spanScratch, this._edgeLabelState(alloc)).lead;
        }

        // Whether a bar is drawn wide enough to carry its labels and icons at the
        // given scale (minBarWidthForLabels). The one test the lane pass, the merge
        // of edge labels and the scene all make, so they never disagree on a bar
        // right at the threshold.
        private _carriesLabels(alloc: ResourceTimelineAllocation, scale: number): boolean {
            return (alloc.endTime - alloc.startTime) * scale >= this.config.minBarWidthForLabels;
        }

        // How collapseMatchingEdgeLabels has a bar draw its start/end labels.
        // States left over from while the option was on are not read once it is
        // off, so turning it off needs no sweep.
        private _edgeLabelState(alloc: ResourceTimelineAllocation): ResourceTimelineEdgeLabels {
            if (!this.config.collapseMatchingEdgeLabels) return NO_EDGE;
            return this._edgeLabels.get(alloc) || NO_EDGE;
        }

        // Whether a bar's end label and the next bar's start label say the same:
        // trimmed, ignoring case. Empty text and placeholders never match.
        private _edgeLabelsMatch(endText: string | null | undefined, startText: string | null | undefined): boolean {
            if (!endText || !startText) return false;
            const a = String(endText).trim().toUpperCase();
            if (!a || !EDGE_LABEL_HAS_WORD.test(a) || EDGE_LABEL_PLACEHOLDERS.indexOf(a) >= 0) return false;
            return a === String(startText).trim().toUpperCase();
        }

        // Decides, for one row's startTime-sorted list at the given scale (pixels
        // per ms), which edge labels collapseMatchingEdgeLabels merges. Each pair
        // of successive bars that do not overlap in time (touching is a junction)
        // and whose facing labels match - the first one's end, the next one's
        // start - is merged while the clear space between them, past their delay
        // bars and edge icons, holds the word with a label gap either side yet is
        // narrower than both labels side by side plus room for one more of them:
        // the two would still read as one stop drawn twice. A merged pair draws
        // the end label once, centered in that space, and keeps the next bar's
        // start label hidden. A space too narrow for the word merges nothing, so
        // both labels are drawn as they would be without the option (and
        // stackOnLabelCollision stacks the pair to keep them readable) rather than
        // dropping the stop from view. A bar too narrow to carry labels draws
        // neither: as the first of a pair there is nothing to merge, as the second
        // there is nothing to hide, yet its neighbour's label still moves - unless
        // alwaysShowBarTexts draws its texts, when either one's edge label is
        // merged, counted and hidden like that of a bar that carries its labels.
        // Its icons are not drawn, so they take nothing from the gap.
        //
        // The states are kept off the allocations (host objects); the strings
        // themselves stay as they are for the tooltip and the accessible name.
        // The lane pass keeps every merged pair on one lane (_assignStackLanes).
        // Records on `row` whether it has a pair that could merge at any zoom.
        private _resolveSharedEdgeLabels(list: ResourceTimelineAllocation[], scale: number, row?: ResourceTimelineRowIndex | null): void {
            const c = this.config;
            if (!c.collapseMatchingEdgeLabels) return;
            const map = this._edgeLabels;
            const gap = c.barLabelGap;
            let pairs = false;
            // Allocated on the first merge: most rows have none.
            let states: (ResourceTimelineEdgeLabels | undefined)[] | null = null;

            for (let i = 1; i < list.length; i++) {
                const left = list[i - 1];
                const right = list[i];
                if (!(left.endTime <= right.startTime)) continue;
                const leftEnd = barText(left, 'end');
                const rightStart = barText(right, 'start');
                if (leftEnd === null || rightStart === null || !this._edgeLabelsMatch(leftEnd.text, rightStart.text)) continue;
                pairs = true;
                // There is no scale before the first layout; _syncLanesToScale
                // resolves again once there is one.
                if (!(scale > 0)) continue;
                const leftShows = this._carriesLabels(left, scale);
                // A first bar too narrow to carry labels still draws its end label
                // under alwaysShowBarTexts, so it is merged as one that carries them.
                if (!leftShows && !c.alwaysShowBarTexts) continue;
                const rightShows = this._carriesLabels(right, scale);
                // Another text in the gap between them has the place of a merged one.
                if (this._extraTextBeside(left, scale, leftShows, true) || this._extraTextBeside(right, scale, rightShows, false)) continue;

                // The clear space between the pair, as times: from past the first
                // bar's end delay bar and end icons to before the next one's start
                // icons and start delay bar - and past the centered icons of
                // either, where they overhang its end on the same center line. The
                // icons of a bar that does not carry its labels are not drawn.
                const from = leftShows
                    ? Math.max(
                        this._effectiveEndTime(left) + this._decorationBox(left).endIcons / scale,
                        left.endTime + this._centerIconOverhang(left, scale) / scale)
                    : this._effectiveEndTime(left);
                const to = rightShows
                    ? Math.min(
                        this._effectiveStartTime(right) - this._decorationBox(right).startIcons / scale,
                        right.startTime - this._centerIconOverhang(right, scale) / scale)
                    : this._effectiveStartTime(right);
                const gapPx = (to - from) * scale;
                const endWidth = this._textWidth(leftEnd);
                if (gapPx < endWidth + 2 * gap) continue;
                // A next bar too narrow to carry labels still draws its start
                // label under alwaysShowBarTexts, so the label counts toward
                // the collision as it does for one that carries them.
                const rightText = rightShows || c.alwaysShowBarTexts;
                const startWidth = rightText ? this._textWidth(rightStart) : 0;
                const collideAt = endWidth + gap + (rightText ? startWidth + gap : 0);
                if (gapPx >= collideAt + Math.max(endWidth, startWidth)) continue;

                if (states === null) states = new Array(list.length);
                const shared = states[i - 1] || (states[i - 1] = newEdgeLabels());
                shared.shareEnd = true;
                shared.anchorTime = (from + to) / 2;
                if (rightText) {
                    const hidden = states[i] || (states[i] = newEdgeLabels());
                    hidden.hideStart = true;
                    hidden.before = leftEnd;
                    hidden.beforeTime = shared.anchorTime;
                }
            }

            if (row) row.edgePairs = pairs;
            for (let i = 0; i < list.length; i++) {
                const state = states !== null ? states[i] : undefined;
                if (state) map.set(list[i], state);
                else map.delete(list[i]);
            }
        }

        // Whether a text of a bar besides its eight fixed ones is drawn on its center
        // line past the end of the bar, or with `atEnd` false before its start, its
        // delay bars included: a placed one there, or one beside a section that reaches
        // so far. Independent of the start and end texts, which are what is merged.
        private _extraTextBeside(alloc: ResourceTimelineAllocation, scale: number, withIcons: boolean, atEnd: boolean): boolean {
            const always = this.config.alwaysShowBarTexts;
            if (!hasExtraTexts(alloc) || !(withIcons || always)) return false;
            const icons = withIcons ? this._decorationBox(alloc) : null;
            const boxes = this._lineTextBoxes;
            if (always) this._arrangeTexts(alloc, scale, withIcons, NO_EDGE_TEXTS);
            else boxes.length = 0;
            const laid = this._layExtraTexts(alloc, scale, withIcons, NO_EDGE_TEXTS, boxes, always ? 'push' : 'claim',
                icons ? icons.startIcons : 0, icons ? icons.endIcons : 0, null, null);
            const from = this._effectiveStartTime(alloc) - alloc.startTime;
            const to = this._effectiveEndTime(alloc) - alloc.startTime;
            return laid.some(l => {
                if (l.baseline !== 'middle') return false;
                const left = this._textLeft(l.t, l.x, l.align) - (l.t.offsetX || 0) + l.shift;
                return atEnd ? left + this._textWidth(l.t) > to * scale + TEXT_TOLERANCE : left < from * scale - TEXT_TOLERANCE;
            });
        }

        // How far, in pixels at the given scale, a bar's centered icon group
        // reaches past each end of the bar: 0 without one or while it fits.
        private _centerIconOverhang(alloc: ResourceTimelineAllocation, scale: number): number {
            const group = this._decorationBox(alloc).centerIcons;
            if (!group) return 0;
            return Math.max(0, (group - (alloc.endTime - alloc.startTime) * scale) / 2);
        }

        // Undoes the merge of one pair (see _resolveSharedEdgeLabels), drawing
        // both its labels beside their bars again.
        private _unshareEdgeLabels(left: ResourceTimelineAllocation, right: ResourceTimelineAllocation): void {
            const map = this._edgeLabels;
            const l = map.get(left);
            if (l) {
                l.shareEnd = false;
                l.anchorTime = 0;
                if (!l.hideStart) map.delete(left);
            }
            const r = map.get(right);
            if (r) {
                r.hideStart = false;
                r.before = null;
                r.beforeTime = 0;
                if (!r.shareEnd) map.delete(right);
            }
        }

        // Vertical offset (in pixels) of a bar's center from its row's center line.
        // Lanes in a multi-lane cluster are stacked by their actual heights, plus
        // barMargin and the room their labels/icons need between them, and the
        // whole stack is centered on the row, so a cluster mixing bar heights and
        // decorations still lays out without overlap. Offsets are computed once per
        // cluster and cached until the bar layout options change. Single-lane bars
        // sit exactly on the center line (offset 0).
        private _stackOffset(alloc: ResourceTimelineAllocation): number {
            const info = this._laneInfo.get(alloc);
            if (!info || info.overflow) return 0;
            const cluster = info.cluster;
            if (!cluster || cluster.laneHeights.length <= 1) return 0;

            const c = this.config;
            // Compared against a generation counter rather than a composite key
            // built from barHeight/barMargin: this runs once per visible bar per
            // frame, and building a string there allocated on the hottest path.
            const key = this._barLayoutGen;
            if (cluster.key !== key) {
                const count = cluster.laneHeights.length;
                const offsets = new Array(count);
                // The stack is centered by its bars, not by its clearance: the row
                // pads the outermost labels just as it pads a single bar's.
                let y = -this._clusterStackHeight(cluster) / 2;
                for (let i = 0; i < count; i++) {
                    if (i > 0) y += c.barMargin + cluster.laneBelow[i - 1] + cluster.laneAbove[i];
                    const h = this._laneBarHeight(cluster, i);
                    offsets[i] = y + h / 2;
                    y += h;
                }
                cluster.offsets = offsets;
                cluster.key = key;
            }
            return cluster.offsets![info.lane];
        }

        // Binary-searches a row's startTime-sorted allocations for the first index
        // that could still intersect a window starting at visStart. Any
        // intersecting allocation has startTime >= visStart - the row's widest
        // effective span, so everything before that lower bound is safely skipped.
        private _firstVisibleAllocationIndex(row: ResourceTimelineRowIndex, visStart: number): number {
            const items = row.items;
            const lowerBound = visStart - row.maxSpanMs;
            let lo = 0;
            let hi = items.length;
            while (lo < hi) {
                const mid = (lo + hi) >> 1;
                if (items[mid].startTime < lowerBound) {
                    lo = mid + 1;
                } else {
                    hi = mid;
                }
            }
            return lo;
        }

        // First index in a startTime-sorted list at which an allocation starting at
        // startTime can be inserted while preserving order.
        private _sortedInsertIndex(list: ResourceTimelineAllocation[], startTime: number): number {
            let lo = 0;
            let hi = list.length;
            while (lo < hi) {
                const mid = (lo + hi) >> 1;
                if (list[mid].startTime <= startTime) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        // Removes one specific allocation from a startTime-sorted list, locating it
        // by its pre-edit start time rather than scanning the whole list.
        private _removeFromSorted(list: ResourceTimelineAllocation[], alloc: ResourceTimelineAllocation, prevStartTime: number): void {
            for (let i = this._sortedInsertIndex(list, prevStartTime) - 1;
                i >= 0 && list[i].startTime === prevStartTime; i--) {
                if (list[i] === alloc) {
                    list.splice(i, 1);
                    return;
                }
            }
            // Fallback if the recorded previous time didn't place it (shouldn't
            // happen, but a missed removal would duplicate the bar).
            const at = list.indexOf(alloc);
            if (at >= 0) list.splice(at, 1);
        }

        // Re-files a single allocation after an edit changed its start time and/or
        // its resource, instead of re-sorting and re-indexing the entire dataset.
        // Only the one or two rows it touches have their lanes recomputed, which is
        // what makes held-down keyboard editing viable on large timelines.
        //
        // An edit of many bars at once (a multi-bar move, its revert) passes a
        // `batch`: the rows touched are collected there instead, and _finishReindex
        // stacks each of them and recomputes the row metrics once for all the bars,
        // rather than once per bar.
        private _reindexAllocation(alloc: ResourceTimelineAllocation, prevResourceId: string, prevStartTime: number, batch?: Set<ResourceTimelineRowIndex>): void {
            const changedRow = alloc.resourceId !== prevResourceId;
            const changedTime = alloc.startTime !== prevStartTime;
            if (!changedRow && !changedTime) {
                // Only the end time moved: order is unaffected, but the row's lanes
                // and span bound still depend on it.
                const row = this._rowIndexFor(alloc.resourceId);
                this._widenRowBounds(row, alloc);
                if (batch) {
                    batch.add(row);
                    return;
                }
                this._assignStackLanes(row.items, row);
                this._recomputeRowMetrics();
                this._reportResourceRows();
                return;
            }

            // Keep the global list ordered by startTime; _indexAllocations relies on
            // that order when it rebuilds every row from scratch.
            if (changedTime) {
                this._removeFromSorted(this.allocations, alloc, prevStartTime);
                this.allocations.splice(
                    this._sortedInsertIndex(this.allocations, alloc.startTime), 0, alloc);
            }

            const from = this.allocationsByResource.get(prevResourceId);
            if (from) this._removeFromSorted(from.items, alloc, prevStartTime);

            let to = changedRow ? this.allocationsByResource.get(alloc.resourceId) : from;
            if (!to) {
                to = this._newRowIndex();
                this.allocationsByResource.set(alloc.resourceId, to);
            }
            to.items.splice(this._sortedInsertIndex(to.items, alloc.startTime), 0, alloc);

            // Bounds only widen here. A row whose longest bar just shrank keeps a
            // conservative (still correct, merely wider) scan window until the next
            // full re-index - cheaper than rescanning the row to tighten it.
            this._widenRowBounds(to, alloc);
            if (batch) {
                batch.add(to);
                if (changedRow && from) batch.add(from);
                return;
            }
            this._assignStackLanes(to.items, to);
            if (changedRow && from) this._assignStackLanes(from.items, from);
            this._recomputeRowMetrics();
            this._reportResourceRows();
        }

        // Completes a batch of _reindexAllocation calls: stacks every row they
        // touched, then recomputes the row metrics and reports the rows once.
        private _finishReindex(batch: Set<ResourceTimelineRowIndex>): void {
            for (const row of batch) this._assignStackLanes(row.items, row);
            this._recomputeRowMetrics();
            this._reportResourceRows();
        }

        // Drops inverted/empty/unknown-resource rows, last-wins on duplicate ids.
        // Warns once per id. Unknown-resource skip is skipped when no resources
        // have been loaded (bare tests that index without a resource list).
        private _sanitizeAllocations(list: ResourceTimelineAllocation[] | null | undefined): ResourceTimelineAllocation[] {
            const known = this._resourceIdSet;
            const haveResources = known && known.size > 0;
            const byId = new Map<string, ResourceTimelineAllocation>();
            const order: ResourceTimelineAllocation[] = [];
            for (let i = 0; i < (list || []).length; i++) {
                const a = list![i];
                if (!a || a.id == null || a.id === '') {
                    this._warnAllocOnce('', 'skipping allocation with empty id');
                    continue;
                }
                if (!(a.endTime > a.startTime)) {
                    this._warnAllocOnce(a.id, `skipping allocation '${a.id}' (end <= start)`);
                    continue;
                }
                if (haveResources && !known.has(a.resourceId)) {
                    this._warnAllocOnce(a.id,
                        `skipping allocation '${a.id}' (unknown resource '${a.resourceId}')`);
                    continue;
                }
                if (byId.has(a.id)) {
                    this._warnAllocOnce('dup:' + a.id, `duplicate allocation id '${a.id}', keeping last`);
                    const prev = byId.get(a.id)!;
                    const idx = order.indexOf(prev);
                    if (idx >= 0) order[idx] = a;
                    byId.set(a.id, a);
                    continue;
                }
                byId.set(a.id, a);
                order.push(a);
            }
            return order;
        }

        private _warnAllocOnce(key: string, message: string): void {
            const k = key || '__empty';
            if (!this._warnedAllocIds) this._warnedAllocIds = new Set();
            if (this._warnedAllocIds.has(k)) return;
            this._warnedAllocIds.add(k);
            console.warn('BitResourceTimeline: ' + message);
        }

        private _patchAlloc(dest: ResourceTimelineAllocation, src: ResourceTimelineAllocation): void {
            dest.resourceId = src.resourceId;
            dest.startTime = src.startTime;
            dest.endTime = src.endTime;
            dest.color = src.color;
            dest.height = src.height;
            dest.texts = src.texts;
            dest.placedTexts = src.placedTexts;
            dest.tooltip = src.tooltip;
            dest.startBar = src.startBar;
            dest.endBar = src.endBar;
            dest.icons = src.icons;
            dest.sections = src.sections;
            dest.data = src.data;
            dest.locked = src.locked;
            dest.className = src.className;
        }

        public setData(resources: ResourceTimelineResource[] | null, start: number, end: number, allocations: ResourceTimelineAllocation[] | null): void {
            this._dataGeneration++;
            this._prepareLoadScroll();
            this._windowed = false;
            this.resources = resources || [];
            this._rebuildResourceStructure();
            this.timeRange = { start, end };
            this.allocations = this._sanitizeAllocations(allocations).sort((a, b) => a.startTime - b.startTime);
            this._indexAllocations();
            this._resetSelectionForLoad();
            this.drag = null;
            this.edit = null;
            this._hideTooltip();
            // Stale focus references would point at allocations no longer present.
            this._focusResource = -1;
            this._focusAlloc = null;
            // A paint is expected as a result of this data change; whenRendered()
            // will wait for it rather than resolving on the next idle frame.
            this._renderPending = true;
            this._relayout();
        }

        // Empties the timeline of its rows and bars (the host's data was taken
        // away). The time range stays, so the axis is painted over an empty
        // content pane rather than the last frame being left on screen. A
        // windowed load ends with it, so no window is asked for or taken any more.
        public clearData(): void {
            this._dataGeneration++;
            this._windowed = false;
            this._windowPending = false;
            clearTimeout(this._windowCheckTimer as number);
            this._windowCheckTimer = null;
            this.resources = [];
            this._rebuildResourceStructure();
            this.allocations = [];
            this._indexAllocations();
            this._resetSelectionForLoad();
            this.drag = null;
            this.edit = null;
            this._hideTooltip();
            this._focusResource = -1;
            this._focusAlloc = null;
            this._renderPending = true;
            this._relayout();
        }

        // Merges allocations by id (last-wins) without clearing selection or
        // keyboard focus. Replacing a focused bar retargets focus onto the new
        // object; other selected ids stay selected.
        public upsertAllocations(batch: ResourceTimelineAllocation[] | null): void {
            if (!batch || !batch.length) return;
            batch = this._sanitizeAllocations(batch);
            if (!batch.length) return;
            const byId = new Map<string, ResourceTimelineAllocation>();
            for (let i = 0; i < this.allocations.length; i++) {
                byId.set(this.allocations[i].id, this.allocations[i]);
            }
            const touched = new Set<string>();

            for (let i = 0; i < batch.length; i++) {
                const incoming = batch[i];
                const prev = byId.get(incoming.id);
                if (prev) {
                    touched.add(prev.resourceId);
                    if (this._focusAlloc === prev) this._focusAlloc = incoming;
                    if (this.edit && this.edit.alloc === prev) this.edit.alloc = incoming;
                    this._detachAllocation(prev);
                }
                byId.set(incoming.id, incoming);
                this._insertAllocation(incoming);
                touched.add(incoming.resourceId);
            }

            for (const resourceId of touched) {
                const row = this.allocationsByResource.get(resourceId);
                if (row) this._assignStackLanes(row.items, row);
            }
            this._recomputeRowMetrics();
            this._reportResourceRows();
            this._relayout();
        }

        // Drops allocations by id from the index, selection and focus. Other
        // selected/focused bars are left alone. Missing ids are ignored.
        public removeAllocations(ids: string[] | null): void {
            if (!ids || !ids.length) return;
            const drop = new Set(ids);
            const byId = new Map<string, ResourceTimelineAllocation>();
            for (let i = 0; i < this.allocations.length; i++) {
                byId.set(this.allocations[i].id, this.allocations[i]);
            }

            let selectionChanged = false;
            const touched = new Set<string>();
            for (const id of drop) {
                const alloc = byId.get(id);
                if (!alloc) continue;
                touched.add(alloc.resourceId);
                this._detachAllocation(alloc);
                if (this.selectedBars.delete(id)) selectionChanged = true;
                if (this._focusAlloc === alloc) this._focusAlloc = null;
                if (this.edit && this.edit.alloc === alloc) this.edit = null;
            }

            for (const resourceId of touched) {
                const row = this.allocationsByResource.get(resourceId);
                if (row) this._assignStackLanes(row.items, row);
            }
            this._recomputeRowMetrics();
            this._reportResourceRows();
            if (selectionChanged) this._notifySelection();
            this._relayout();
        }

        private _detachAllocation(alloc: ResourceTimelineAllocation): void {
            this._removeFromSorted(this.allocations, alloc, alloc.startTime);
            const row = this.allocationsByResource.get(alloc.resourceId);
            if (row) this._removeFromSorted(row.items, alloc, alloc.startTime);
        }

        private _insertAllocation(alloc: ResourceTimelineAllocation): void {
            this.allocations.splice(this._sortedInsertIndex(this.allocations, alloc.startTime), 0, alloc);
            let row = this.allocationsByResource.get(alloc.resourceId);
            if (!row) {
                row = this._newRowIndex();
                this.allocationsByResource.set(alloc.resourceId, row);
            }
            row.items.splice(this._sortedInsertIndex(row.items, alloc.startTime), 0, alloc);
            this._widenRowBounds(row, alloc);
        }

        // ---- Streaming (chunked) data load ----
        //
        // For very large datasets, the host streams allocations in bounded batches
        // (beginData -> appendAllocations* -> endData) instead of one giant
        // setData call, so a single multi-megabyte interop message doesn't block
        // the SignalR circuit (Blazor Server) or stall the main thread
        // serializing/parsing it all at once. The empty grid is painted up front
        // so structure appears while the batches arrive; sorting and indexing run
        // once at endData.
        public beginData(resources: ResourceTimelineResource[] | null, start: number, end: number, total: number): void {
            this._dataGeneration++;
            this._prepareLoadScroll();
            // The batches still to arrive will grow the rows that stacking makes
            // taller, so endData re-applies this once the layout has settled.
            this._streamScroll = this._pendingScroll;
            this._windowed = false;
            this.resources = resources || [];
            this._rebuildResourceStructure();
            this.timeRange = { start, end };
            this.allocations = [];
            this.allocationsByResource = new Map();
            this._resetSelectionForLoad();
            this.drag = null;
            this.edit = null;
            this._hideTooltip();
            this._focusResource = -1;
            this._focusAlloc = null;
            // Accumulates the incoming batches until endData.
            this._loadBuffer = [];
            this._loadExpected = total > 0 ? total : 0;
            // A paint is expected once endData runs; whenRendered() waits for it
            // rather than resolving on the empty-grid frame painted here.
            this._renderPending = true;
            this._relayout();
        }

        public appendAllocations(batch: ResourceTimelineAllocation[] | null): void {
            if (!this._loadBuffer || !batch) return;
            // Push individually: spreading a large array into push() can overflow
            // the call stack, and concat would reallocate on every batch.
            for (let i = 0; i < batch.length; i++) {
                this._loadBuffer.push(batch[i]);
            }
        }

        public endData(): void {
            this._dataGeneration++;
            const buffer = this._loadBuffer || [];
            this._loadBuffer = null;
            this._loadExpected = 0;
            this._pendingScroll = this._streamScroll;
            this._streamScroll = null;
            this.allocations = this._sanitizeAllocations(buffer).sort((a, b) => a.startTime - b.startTime);
            this._indexAllocations();
            this._hideTooltip();
            this._focusResource = -1;
            this._focusAlloc = null;
            this._renderPending = true;
            this._relayout();
        }

        public clearSelection(): void {
            this._clearSelectionInternal();
        }

        // Applies new visual options at runtime (e.g. theme, time-zone or renderer
        // change). Dimensions may change, so the layout is recomputed and repainted.
        public setOptions(options: any): void {
            this._reconfigure(() => this._applyOptions(options), options);
        }

        // Puts the theme in force on the component's root under the options (see
        // ResourceTimelineTheme): config.colors becomes the built-in colors,
        // overlaid by the theme's, overlaid in turn by every color an options
        // object has ever set; and each default font no option has ever set
        // (barLabelFont, dateLabelFont, hourLabelFont, resourceLabelFont,
        // resourceGroupFont, resourceChevronFont) is drawn in the theme's font
        // family, at its built-in weight and size. Everything that follows the
        // colors and the fonts is refreshed exactly as an options change refreshes
        // it. Safe before any data or time range has arrived.
        public setTheme(theme: ResourceTimelineTheme): void {
            if (this._disposed) return;
            this._theme = theme || null;
            this._reconfigure(() => this._applyTheme(), null);
        }

        // Writes a config change through `apply` - the options of setOptions, or
        // the theme layer - and refreshes everything derived from what it changed:
        // the formatters, the now timer, the lane records and row metrics, the
        // renderer, the tooltip's look, the splitter, the Escape claim and the
        // layout. `options` is the options object applied, null for a theme.
        private _reconfigure(apply: () => void, options: any): void {
            const prevRenderer = String(this.config.renderer || 'canvas').toLowerCase();
            const prevBarHeight = this.config.barHeight;
            const prevBarMargin = this.config.barMargin;
            const prevResourceHeight = this.config.resourceHeight;
            const prevNowRefresh = this.config.nowLineRefreshMs;
            const prevMaxStack = this.config.maxStackLanes;
            // The decoration measurements are baked into the lane records when they
            // are built, so everything they are taken from has to force a rebuild.
            const prevClearance = this.config.stackLabelClearance;
            const prevCollision = this.config.stackOnLabelCollision;
            const prevCollapse = this.config.collapseMatchingEdgeLabels;
            const prevAlwaysTexts = this.config.alwaysShowBarTexts;
            const prevLabelGap = this.config.barLabelGap;
            const prevLabelFont = this.config.barLabelFont;
            const prevIconSize = this.config.barIconSize;
            const prevLabelMinWidth = this.config.minBarWidthForLabels;
            const prevDisabled = !!this.config.disabled;
            const prevShowTooltips = !!this.config.showTooltips;
            // The row heights can change here or in the layout below. An anchor
            // still waiting for a layout was taken off the rows as they were, and
            // stands unless the view was scrolled since.
            const waiting = this._pendingRowAnchor;
            if (this._hasTimeRange() && this._rows.length && (!waiting || waiting.scrollY !== this.scrollY)) {
                this._pendingRowAnchor = this._captureRowAnchor();
            }
            apply();
            this._rebuildDateFormatters();
            // Disabling takes effect at once: the gesture in progress is canceled
            // and the hover it may show goes away.
            if (this.config.disabled && !prevDisabled) {
                this._cancelGestures();
                this._hideTooltip();
                this._setCursor('');
            } else if (!this.config.showTooltips && prevShowTooltips) {
                // So does turning the tooltips off: the one that is up, and the
                // one still waiting out its delay (and a TooltipTemplate's hover).
                this._hideTooltip();
            }
            if (this.config.nowLineRefreshMs !== prevNowRefresh) {
                this._stopNowTimer();
                this._startNowTimer();
            }
            // Cached stacking offsets are derived from these two; invalidate them.
            const barLayoutChanged =
                this.config.barHeight !== prevBarHeight || this.config.barMargin !== prevBarMargin;
            // Lane records themselves - their membership, or the clearance they
            // reserve - have to be rebuilt rather than just laid out again.
            const decorMetricsChanged =
                this.config.barHeight !== prevBarHeight
                || this.config.barLabelGap !== prevLabelGap
                || this.config.barLabelFont !== prevLabelFont
                || this.config.barIconSize !== prevIconSize;
            const collisionOn = this.config.stackOnLabelCollision;
            const clearanceOn = this.config.stackLabelClearance;
            // Which edge labels are merged is decided by the lane pass, from the
            // label widths, the gap, the icons and the label width threshold.
            const collapseOn = this.config.collapseMatchingEdgeLabels;
            const alwaysTextsChanged = this.config.alwaysShowBarTexts !== prevAlwaysTexts;
            if (decorMetricsChanged || collisionOn !== prevCollision || clearanceOn !== prevClearance || alwaysTextsChanged) this._decorGen++;
            const lanesChanged =
                this.config.maxStackLanes !== prevMaxStack
                || clearanceOn !== prevClearance
                || collisionOn !== prevCollision
                || collapseOn !== prevCollapse
                // The room the lanes keep for the texts of a bar, beside it and past
                // the icons on it, depends on it, and so do the start labels a merge
                // hides.
                || ((collisionOn || collapseOn || clearanceOn) && alwaysTextsChanged)
                || ((clearanceOn || prevClearance) && decorMetricsChanged)
                || ((collisionOn || prevCollision || collapseOn) && (
                    decorMetricsChanged
                    || this.config.minBarWidthForLabels !== prevLabelMinWidth));
            if (barLayoutChanged || lanesChanged) this._barLayoutGen++;
            if (lanesChanged) {
                this._reassignAllLanes();
            } else if (barLayoutChanged || this.config.resourceHeight !== prevResourceHeight) {
                // Tallest cluster per row can change when mixed explicit heights
                // compete with default-height multi-lane stacks, or texts that need
                // more than the row's padding with a higher stack that does not.
                this._refreshMaxClusterLanes();
            }
            // The group separators take room between the rows; the room they take
            // is cheap to work out again, so any separators passed in redo it.
            if (barLayoutChanged || lanesChanged
                || this.config.resourceHeight !== prevResourceHeight
                || (options && options.groupSeparators != null)) {
                this._recomputeRowMetrics();
                this._reportResourceRows();
            }
            // An explicit pixelsPerHour in the options supersedes any runtime zoom.
            if (options && options.pixelsPerHour != null) {
                this._userPixelsPerHour = null;
            }
            const nextRenderer = String(this.config.renderer || 'canvas').toLowerCase();
            if (nextRenderer !== prevRenderer) {
                this._swapRenderer(nextRenderer);
            }
            // The tooltip took its look from the config when it was created.
            if (this._tooltip) this._tooltip.setStyle(this._tooltipStyle());
            this._syncEscapeClaim();
            if (this._hasTimeRange()) {
                this._relayout();
            } else {
                this.render();
                this._syncAxisSplitterChrome();
            }
        }

        // Ends the gesture in progress without completing it, the way a
        // pointercancel does: an edit's preview is dropped, a column resize goes
        // back to its starting width, and a marquee's selection back to the one
        // it started from - nothing has reported it yet. The caller repaints.
        private _cancelGestures(): void {
            const surface = this.renderer ? this.renderer.surface : null;
            const edit = this.edit;
            if (edit) {
                this.edit = null;
                if (surface) {
                    try { surface.releasePointerCapture(edit.pointerId); } catch { /* ignore */ }
                }
            }
            const drag = this.drag;
            if (drag) {
                this.drag = null;
                this._marqueeDirty = false;
                if (surface) {
                    try { surface.releasePointerCapture(drag.pointerId); } catch { /* ignore */ }
                }
                this.selectedBars = drag.baseSelection;
            }
            this._touch = null;
            this._press = null;
            this._suppressClick = false;
            const resize = this._axisResize;
            if (resize) {
                this._endAxisResize(resize.pointerId);
                this._setResourceAxisWidth(resize.startWidth, false);
            }
        }

        // ---- Zoom (horizontal scale) ----

        // Current effective horizontal scale, in pixels per hour.
        public getPixelsPerHour(): number {
            return this._pixelsPerHour;
        }

        // Sets an explicit scale in pixels per hour (clamped to the configured
        // min/max), keeping the time under the viewport center fixed. Pass null to
        // return to auto (one day per viewport, or the configured value).
        public setPixelsPerHour(pph: number | null): number {
            this._applyZoom(pph, null);
            return this._pixelsPerHour;
        }

        // Multiplies the current scale by a factor, keeping the time under the given
        // surface x (or the viewport center) fixed. Returns the new scale.
        public zoomBy(factor: number, anchorCanvasX?: number | null): number {
            if (!(factor > 0)) return this._pixelsPerHour;
            this._applyZoom(this._pixelsPerHour * factor, anchorCanvasX);
            return this._pixelsPerHour;
        }

        public zoomIn(anchorCanvasX?: number | null): number { return this.zoomBy(1.5, anchorCanvasX); }
        public zoomOut(anchorCanvasX?: number | null): number { return this.zoomBy(1 / 1.5, anchorCanvasX); }

        // Zooms so exactly `days` days fill the content area (the viewport minus
        // the resource axis), keeping the time under the given surface x (or the
        // viewport center) fixed. The resulting scale is clamped to the configured
        // min/max. days that are not a finite positive number are a no-op.
        public zoomToDays(days: number, anchorCanvasX?: number | null): number {
            if (!(days > 0) || !Number.isFinite(days)) return this._pixelsPerHour;
            this._applyZoom(this._visibleWidth / (days * 24), anchorCanvasX);
            return this._pixelsPerHour;
        }

        // Returns to auto/config scale.
        public resetZoom(): number {
            this._applyZoom(null, null);
            return this._pixelsPerHour;
        }

        // Applies a new scale and repositions the scroll so the anchored time stays
        // under the same x. anchorCanvasX defaults to the viewport center.
        private _applyZoom(pph: number | null, anchorCanvasX: number | null | undefined): void {
            if (!this._hasTimeRange()) {
                this._userPixelsPerHour = pph;
                this._relayout();
                return;
            }

            const ax = (anchorCanvasX != null)
                ? anchorCanvasX
                : this.config.resourceAxisWidth + this._visibleWidth / 2;
            // Time currently under the anchor (uses the pre-zoom scale and scroll).
            const anchorTime = this.getXToTime(ax);
            // Zooming can change which bars collide, and so how tall their rows are
            // (stackOnLabelCollision). Hold the top row in place across that, or the
            // view would drift vertically as the user zooms.
            const rowAnchor = this._captureRowAnchor();

            this._userPixelsPerHour = pph;
            // Recompute scale + spacer at the new zoom before repositioning.
            this._relayout();
            this._restoreRowAnchor(rowAnchor);

            // Scroll so anchorTime maps back to the same anchor x. Work in virtual
            // space, then map onto the capped native scrollbar. Syncing scrollX and
            // repainting now avoids a one-frame flash at the old scroll position
            // before the async scroll event arrives.
            const contentX = (anchorTime - this.timeRange.start!) * this._pixelsPerMs;
            this._setVirtualScrollX(contentX - (ax - this.config.resourceAxisWidth));
            this.render();
            // Zoom changes the visible time span; the loaded window may no longer
            // cover it (especially zooming out), so check for a refetch.
            this._scheduleWindowCheck();
            this._notifyViewIfChanged();
        }

        // ---- On-demand (windowed) data loading ----

        // Puts the engine into windowed mode: resources and overall range are set,
        // an empty grid is painted, and allocations arrive later per fetched window
        // (see getVisibleWindow / applyAllocationWindow / _requestWindowIfNeeded).
        // `session` is the token of this load (see _windowSession): the requests
        // carry it, and only a window applied with it is taken.
        public beginWindowed(resources: ResourceTimelineResource[] | null, start: number, end: number, session: number = 0): void {
            this._dataGeneration++;
            this._prepareLoadScroll();
            this.resources = resources || [];
            this._rebuildResourceStructure();
            this.timeRange = { start, end };
            this.allocations = [];
            this.allocationsByResource = new Map();
            this._resetSelectionForLoad();
            this.drag = null;
            this.edit = null;
            this._hideTooltip();
            this._focusResource = -1;
            this._focusAlloc = null;

            this._windowed = true;
            this._windowSession = session;
            this._loadedStart = 0;
            this._loadedEnd = 0;
            this._windowRequestId = 0;
            this._windowAppliedId = -1;
            this._windowPending = false;
            // The initial window is .NET's to fetch (getVisibleWindow); a check
            // scheduled by an earlier session must not ask for it a second time.
            clearTimeout(this._windowCheckTimer as number);
            this._windowCheckTimer = null;

            this._renderPending = true;
            this._relayout();
        }

        // The time window the engine wants loaded for the current viewport: the
        // visible range widened by windowBufferFactor viewports on each side and
        // clamped to the overall range. Returned as [startMs, endMs] for interop.
        public getVisibleWindow(): number[] {
            return this._windowFetchRange();
        }

        private _windowFetchRange(): number[] {
            return this._windowRange(this.config.windowBufferFactor);
        }

        // Never wider than what a fetch loads: a threshold above the buffer factor
        // would leave every fetched window short of the range it was needed for,
        // and ask for the next one at once.
        private _windowNeededRange(): number[] {
            const c = this.config;
            return this._windowRange(Math.min(c.windowRefetchThreshold || 0, c.windowBufferFactor || 0));
        }

        // Visible time range widened by `factor` viewports on each side, clamped to
        // the overall range.
        private _windowRange(factor: number): number[] {
            const c = this.config;
            const visStart = this.getXToTime(c.resourceAxisWidth);
            const visEnd = this.getXToTime(this._viewportW);
            const widthT = Math.max(1, visEnd - visStart);
            const buf = widthT * (factor || 0);
            const s = Math.max(this.timeRange.start!, Math.floor(visStart - buf));
            const e = Math.min(this.timeRange.end!, Math.ceil(visEnd + buf));
            return [s, e];
        }

        private _scheduleWindowCheck(): void {
            if (!this._windowed) return;
            clearTimeout(this._windowCheckTimer as number);
            this._windowCheckTimer = setTimeout(
                () => this._requestWindowIfNeeded(), this.config.windowDebounceMs || 0);
        }

        // Requests a new window from .NET when the loaded window no longer covers the
        // needed (lightly buffered) visible range. Coalesces duplicate requests and
        // tags each with an id so stale responses can be dropped on arrival.
        private _requestWindowIfNeeded(): void {
            if (!this._windowed || !this.dotNetRef || !this._hasTimeRange()) return;

            const [ns, ne] = this._windowNeededRange();
            if (this._loadedStart <= ns && this._loadedEnd >= ne) return; // covered

            const [fs, fe] = this._windowFetchRange();
            // Skip if an outstanding request already covers this fetch window.
            if (this._windowPending && this._pendingStart <= fs && this._pendingEnd >= fe) return;

            const id = ++this._windowRequestId;
            const session = this._windowSession;
            this._windowPending = true;
            this._pendingStart = fs;
            this._pendingEnd = fe;
            this.dotNetRef.invokeMethodAsync('RequestAllocationWindow', id, fs, fe, session)
                .catch((error) => {
                    if (session === this._windowSession) this._windowPending = false;
                    console.error('BitResourceTimeline window request failed:', error);
                });
        }

        // Applies a fetched window's allocations. Ignores a window of another
        // session (a load of an earlier Config, see _windowSession), and responses
        // older than the last applied one so a slow fetch can't overwrite a newer
        // window.
        //
        // The loaded window becomes [loadedStart, loadedEnd], and the app returns
        // every allocation overlapping it: so what is loaded afterwards is exactly
        // the payload. A bar the payload no longer holds was deleted, or moved out
        // of the window, and is dropped even where its old position overlaps the
        // window. A bar it still holds keeps its object (patched in place), so the
        // selection, the focus and an edit in progress keep pointing at it.
        public applyAllocationWindow(requestId: number, allocations: ResourceTimelineAllocation[] | null, loadedStart: number, loadedEnd: number, session: number = 0): void {
            if (!this._windowed || session !== this._windowSession) return;
            if (requestId < this._windowAppliedId) return;
            this._windowAppliedId = requestId;
            if (requestId >= this._windowRequestId) this._windowPending = false;

            const incoming = this._sanitizeAllocations(allocations);
            const incomingById = new Map<string, ResourceTimelineAllocation>();
            for (let i = 0; i < incoming.length; i++) incomingById.set(incoming[i].id, incoming[i]);

            const next: ResourceTimelineAllocation[] = [];
            const kept = new Set<string>();
            let selectionChanged = false;
            for (let i = 0; i < this.allocations.length; i++) {
                const alloc = this.allocations[i];
                const inc = incomingById.get(alloc.id);
                if (inc) {
                    this._patchAlloc(alloc, inc);
                    next.push(alloc);
                    kept.add(alloc.id);
                } else {
                    if (this.selectedBars.delete(alloc.id)) selectionChanged = true;
                    if (this._focusAlloc === alloc) this._focusAlloc = null;
                    if (this.edit && this.edit.alloc === alloc) this.edit = null;
                }
            }
            for (let i = 0; i < incoming.length; i++) {
                if (!kept.has(incoming[i].id)) next.push(incoming[i]);
            }
            next.sort((a, b) => a.startTime - b.startTime);
            this.allocations = next;
            // The bars already on screen stay on their lanes.
            this._indexAllocations(true);
            this._loadedStart = loadedStart;
            this._loadedEnd = loadedEnd;
            this._hideTooltip();
            if (this.edit && this.edit.alloc && !this.allocations.includes(this.edit.alloc)) {
                this.edit = null;
            }
            if (selectionChanged) this._notifySelection();
            this._renderPending = true;
            // Stacking the new bars can change row heights, so the scroll spacer is
            // sized again (as upsertAllocations does), not just repainted.
            this._relayout();
        }

        // Returns the ids of the currently selected bars, in selection order.
        public getSelectedBarIds(): string[] {
            return Array.from(this.selectedBars);
        }

        public selectBars(ids: string[] | null, additive: boolean): void {
            const previous = new Set(this.selectedBars);
            const list = ids || [];
            if (!additive) this.selectedBars.clear();
            const present = new Set(this.allocations.map(a => a.id));
            for (let i = 0; i < list.length; i++) {
                if (present.has(list[i])) this.selectedBars.add(list[i]);
            }
            if (list.length) this._selectionAnchorId = list[list.length - 1];
            this._commitSelectionIfChanged(previous);
        }

        public scrollToAllocation(id: string): boolean {
            const alloc = this.allocations.find(a => a.id === id);
            if (!alloc) return false;
            const idx = this._rowIndexById.get(alloc.resourceId);
            if (idx !== undefined) this._scrollRowIntoView(idx, alloc);
            this._scrollAllocStartIntoView(alloc);
            this.render();
            this._notifyViewIfChanged();
            return true;
        }

        public scrollToResource(id: string): boolean {
            const idx = this._rowIndexById.get(id);
            if (idx === undefined) return false;
            this._scrollRowIntoView(idx);
            this.render();
            this._notifyViewIfChanged();
            return true;
        }

        private _scrollRowIntoView(resourceIndex: number, alloc: ResourceTimelineAllocation | null = null): void {
            const sy = this._rowScrollY(resourceIndex, alloc);
            if (sy !== this.scrollY) this._setScrollY(sy);
        }

        // The vertical scroll offset, nearest to the current one, that shows a row
        // whole. A row higher than the view has no such offset: it shows the bar
        // given, with its texts and icons, or else the top of the row unless the
        // row fills the view already.
        private _rowScrollY(resourceIndex: number, alloc: ResourceTimelineAllocation | null): number {
            const viewH = Math.max(this._viewportH - this.config.timeAxisHeight, 0);
            const viewTop = this.scrollY;
            const viewBottom = viewTop + viewH;
            let top = this._rowContentTop(resourceIndex);
            let bottom = top + this._rowHeight(resourceIndex);
            if (bottom - top > viewH) {
                if (!alloc) return top <= viewTop && bottom >= viewBottom ? viewTop : top;
                const band = this._barContentBand(alloc, resourceIndex);
                const box = this._decorationBox(alloc);
                top = Math.max(top, band.top - box.above);
                bottom = Math.min(bottom, band.bottom + box.below);
                // Too high for the view even so: the bar itself is what has to show.
                if (bottom - top > viewH) {
                    top = band.top;
                    bottom = Math.min(band.bottom, top + viewH);
                }
            }
            if (top < viewTop) return top;
            return bottom > viewBottom ? bottom - viewH : viewTop;
        }

        private _scrollAllocStartIntoView(alloc: ResourceTimelineAllocation): void {
            const margin = 24;
            const startC = this._timeToContentX(this._effectiveStartTime(alloc));
            const viewLeft = this.scrollX;
            const viewRight = viewLeft + this._visibleWidth;
            if (startC >= viewLeft && startC <= viewRight) return;
            this._setVirtualScrollX(Math.max(0, startC - margin));
        }

        private _notifyViewIfChanged(): void {
            if (!this.config.viewReports || !this.dotNetRef || !this._hasTimeRange() || !(this._pixelsPerMs > 0)) return;
            const start = Math.round(this.getXToTime(this.config.resourceAxisWidth));
            const end = Math.round(this.getXToTime(this.config.resourceAxisWidth + this._visibleWidth));
            const pph = this._pixelsPerHour;
            const last = this._lastView;
            if (last && last.start === start && last.end === end && last.pph === pph) return;
            this._lastView = { start, end, pph };
            this.dotNetRef.invokeMethodAsync('OnViewChanged', start, end, pph)
                .catch((error) => console.error('BitResourceTimeline view callback failed:', error));
        }

        private _copySelection(): void {
            const ids = this.selectedBars.size
                ? Array.from(this.selectedBars)
                : (this._focusAlloc ? [this._focusAlloc.id] : []);
            this._copyClipboard = ids;
            if (ids.length) this._announce(this._text('copiedFormat', ids.length));
        }

        private async _pasteClipboard(): Promise<void> {
            if (!this._copyClipboard.length || !this.dotNetRef) return;
            const offsetMs = this._editStepMs();
            const resourceId = this._focusAlloc
                ? this._focusAlloc.resourceId
                : (this._focusResource >= 0 && this._rows[this._focusResource]
                    ? this._rows[this._focusResource].resource.id
                    : null);
            const generation = this._dataGeneration;
            let created: ResourceTimelineAllocation[] | null;
            try {
                created = await this.dotNetRef.invokeMethodAsync<ResourceTimelineAllocation[] | null>(
                    'OnAllocationsCopying', this._copyClipboard, offsetMs, resourceId);
            } catch (error) {
                console.error('BitResourceTimeline copy callback failed:', error);
                return;
            }
            // The copies were made of data replaced while the host built them.
            if (generation !== this._dataGeneration) return;
            if (!created || !created.length) return;
            this.upsertAllocations(created);
            this._announce(this._text('pastedFormat', created.length));
        }

        private async _deleteSelection(): Promise<void> {
            const ids = this.selectedBars.size
                ? Array.from(this.selectedBars)
                : (this._focusAlloc ? [this._focusAlloc.id] : []);
            if (!ids.length) return;
            if (this.dotNetRef) {
                const generation = this._dataGeneration;
                try {
                    const allowed = await this.dotNetRef.invokeMethodAsync<boolean>('OnAllocationsDeleting', ids);
                    // Replaced while the host answered: the same ids may name new
                    // bars now, which nobody asked to delete.
                    if (generation !== this._dataGeneration) return;
                    if (allowed === false) {
                        this._announce(this._text('deleteRefused'));
                        return;
                    }
                } catch (error) {
                    console.error('BitResourceTimeline delete callback failed:', error);
                    return;
                }
            }
            this.removeAllocations(ids);
            this._announce(this._text('deletedFormat', ids.length));
        }

        private _weekStartDay(): number {
            if (this.config.firstDayOfWeek != null && this.config.firstDayOfWeek !== '') {
                return (this.config.firstDayOfWeek as number) | 0;
            }
            try {
                // weekInfo/getWeekInfo are newer than the DOM typings. Without a
                // locale of its own the timeline follows the viewer's, the one Intl
                // formats in by default (Intl.Locale itself takes no default).
                const locale = this.config.locale || new Intl.DateTimeFormat().resolvedOptions().locale;
                const loc: any = new Intl.Locale(locale);
                const info = loc.weekInfo || (typeof loc.getWeekInfo === 'function' ? loc.getWeekInfo() : null);
                if (info && info.firstDay != null) {
                    return info.firstDay === 7 ? 0 : info.firstDay;
                }
            } catch { /* Intl.Locale weekInfo is not everywhere */ }
            return 1;
        }

        // Resolves after the next render's paint completes. Lets the host hide a
        // loading overlay only once the bars are actually on screen. If no render
        // is pending (nothing to draw), resolves on the next frame.
        //
        // Animation frames do not run in a background tab, and the host awaits
        // this while it holds its load gate, so it never waits on one alone: in a
        // hidden document it resolves at once (nothing is on screen to wait for),
        // and otherwise after WHEN_RENDERED_TIMEOUT_MS at the latest.
        public whenRendered(): Promise<void> {
            return new Promise((resolve) => {
                if (typeof document !== 'undefined' && document.visibilityState === 'hidden') {
                    resolve();
                    return;
                }
                let done = false;
                let timer: ReturnType<typeof setTimeout> | null = null;
                const finish = () => {
                    if (done) return;
                    done = true;
                    if (timer !== null) clearTimeout(timer);
                    resolve();
                };
                timer = setTimeout(finish, WHEN_RENDERED_TIMEOUT_MS);
                if (this.animationFrame || this._renderPending) {
                    this._renderedResolvers.push(finish);
                } else {
                    requestAnimationFrame(finish);
                }
            });
        }

        public dispose(): void {
            // Checked by async callbacks (image loads) that can still fire after
            // teardown and would otherwise touch a disposed engine.
            this._disposed = true;
            if (this.animationFrame) cancelAnimationFrame(this.animationFrame);
            if (this._scrollRaf) cancelAnimationFrame(this._scrollRaf);
            this._stopNowTimer();
            if (this._tooltip) {
                this._tooltip.dispose();
                this._tooltip = null;
            }
            if (this._windowCheckTimer) {
                clearTimeout(this._windowCheckTimer as number);
                this._windowCheckTimer = null;
            }
            if (this._resizeObserver) {
                this._resizeObserver.disconnect();
                this._resizeObserver = null;
            }
            window.removeEventListener('resize', this._onResize);
            window.removeEventListener('scroll', this._onAnyScroll, { capture: true });
            const fonts = (document as any).fonts;
            if (fonts && fonts.removeEventListener) {
                fonts.removeEventListener('loadingdone', this._onFontsLoaded);
                fonts.removeEventListener('loading', this._onFontsLoading);
            }
            this.wrapper.removeEventListener('scroll', this._onScroll);
            this.wrapper.removeEventListener('keydown', this._onKeyDown);
            this.wrapper.removeEventListener('focus', this._onFocusIn);
            this.wrapper.removeEventListener('blur', this._onFocusOut);
            if (this._cornerRoot) {
                this._cornerRoot.removeEventListener('click', this._onCornerClick);
                this._cornerRoot.removeEventListener('contextmenu', this._onCornerContextMenu);
                this._cornerRoot = null;
            }
            // Nothing acts on an Escape any more (see _syncEscapeClaim).
            this.wrapper.removeAttribute('data-bit-esc');
            this._escClaimed = false;
            this._unbindSurfaceEvents();
            this._bindOverlayInput(null);
            this._teardownAxisSplitter();
            if (this.renderer) {
                this.renderer.dispose();
                this.renderer = null;
            }
            const contentDiv = this._contentDiv || this.wrapper.querySelector('.bit-rtm-spc');
            if (contentDiv) contentDiv.remove();
            this._contentDiv = null;
            if (this._liveRegion) {
                this._liveRegion.remove();
                this._liveRegion = null;
            }
            // Detach handlers first: an image still in flight keeps its onload
            // closure - and through it this engine - alive until the load settles.
            for (const img of this.imageCache.values()) {
                img.onload = null;
                img.onerror = null;
            }
            this.imageCache.clear();
            this._flushRenderedResolvers();
            this.dotNetRef = null;
        }
    }
}
