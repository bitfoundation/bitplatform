using System.Text.Json.Serialization;

namespace Bit.BlazorUI;

/// <summary>
/// Optional visual configuration for the timeline: axis/row dimensions, bar
/// sizing, fonts, colors and the content-pane surface. Every property is
/// nullable; those left <c>null</c> keep the value in force - the renderer's
/// default (or, for colors and fonts, the bit theme's) on the first apply, and
/// whatever an earlier instance set afterwards - so a partial instance
/// overrides only what it sets. Assign to the component's <c>Options</c>
/// parameter. Assigning a new instance re-applies the options (and re-lays-out
/// the timeline).
/// </summary>
public class BitResourceTimelineOptions
{
    /// <summary>
    /// Minimum height of each resource row, in pixels. Rows grow automatically
    /// when overlapping allocations stack taller than this so bars stay inside
    /// the row with the same top/bottom padding a single default-height bar has.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ResourceHeight { get; set; }

    /// <summary>Height of the time axis (both date and hour rows), in pixels.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TimeAxisHeight { get; set; }

    /// <summary>Width of the resource axis (the left label column), in pixels.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ResourceAxisWidth { get; set; }

    /// <summary>
    /// Whether the user can drag (or keyboard-resize) the divider at the right
    /// edge of the resource column to change its width. Defaults to <c>true</c>.
    /// The starting width is <see cref="ResourceAxisWidth"/>; the committed
    /// width is reported via the component's <c>OnResourceAxisWidthChanged</c>
    /// callback so a host can persist it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ResourceAxisResizable { get; set; }

    /// <summary>
    /// Minimum width (in pixels) the resource column can be resized to.
    /// Defaults to 80. The viewport still keeps a 100px content area, so a
    /// very narrow host may not be able to reach this floor.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ResourceAxisMinWidth { get; set; }

    /// <summary>
    /// Maximum width (in pixels) the resource column can be resized to.
    /// Left unset there is no host cap: the column still cannot grow past the
    /// viewport minus 100px of content area. Set an explicit value to stop
    /// earlier; once a cap was applied, <c>0</c> removes it again (<c>null</c>
    /// keeps the cap in force).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ResourceAxisMaxWidth { get; set; }

    /// <summary>
    /// Height of the date row within the time axis, in pixels. The date row labels each day, and
    /// thins as the zoom drops so its labels never overlap: every other day, then weeks, months,
    /// quarters, half years and years.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DateRowHeight { get; set; }

    /// <summary>Default bar height used when an allocation sets no explicit height, in pixels.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BarHeight { get; set; }

    /// <summary>
    /// Vertical distance (in pixels) between allocation bars that overlap in time
    /// on the same resource row. Overlapping bars are stacked apart around the
    /// row's center line instead of being drawn on top of each other; this sets
    /// the gap between them (<c>0</c> stacks them touching). The row grows as
    /// needed so the stack keeps consistent top/bottom padding. Bars that
    /// overlap nothing stay centered in their row. Defaults to 2.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BarMargin { get; set; }

    /// <summary>
    /// When <c>true</c> (the default), the gap between bars that overlap in time
    /// also covers the vertical room each bar's labels and icons need, so their
    /// text stays readable instead of being drawn over the neighbouring bar -
    /// <see cref="BarMargin"/> on its own only keeps the bars themselves apart.
    /// Rows grow to fit. The room between two lanes does not depend on the zoom
    /// level, though the number of lanes does while
    /// <see cref="StackOnLabelCollision"/> is on: rows then reflow while zooming,
    /// most of all with <see cref="AlwaysShowBarTexts"/>. Set to <c>false</c> for
    /// the tighter stack of undecorated bars.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? StackLabelClearance { get; set; }

    /// <summary>
    /// When <c>true</c> (the default), bars are stacked into separate lanes when
    /// what they <i>paint</i> would collide - their labels, icons and delay bars,
    /// not just the bars - rather than only when their times overlap. Two bars a
    /// few minutes apart both draw their end/start labels into the gap between
    /// them, and a single lane cannot hold both legibly.
    /// <para>
    /// A collision is measured in pixels, so lane membership (and therefore row
    /// height) is recomputed when the zoom or the viewport width changes the
    /// horizontal scale. Bars too narrow to carry decorations at all (see
    /// <see cref="MinBarWidthForLabels"/>) claim no extra room, so zooming out
    /// collapses the stacks again rather than growing them - unless
    /// <see cref="AlwaysShowBarTexts"/> draws their texts, which then claim the
    /// room they take at every zoom level.
    /// </para>
    /// <para>
    /// The texts above and below the sections of a bar
    /// (<see cref="BitResourceTimelineBarSection.Texts"/>) are likewise kept on a
    /// line of their own, between the bar and its own texts, as long as
    /// <see cref="StackLabelClearance"/> keeps room for both.
    /// </para>
    /// Set to <c>false</c> to stack on a time overlap alone, and to draw the texts
    /// of a bar and of its sections on one line.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? StackOnLabelCollision { get; set; }

    /// <summary>
    /// When <c>true</c>, two bars of a row that do not overlap in time and whose
    /// facing labels say the same - the first bar's
    /// <see cref="BitResourceTimelineBarTexts.End"/> and the next one's
    /// <see cref="BitResourceTimelineBarTexts.Start"/>, such as the airport
    /// between two legs of a flight - draw that text once instead of twice into
    /// the gap between them. The labels are compared trimmed and ignoring case;
    /// empty ones and placeholders never match: a label with no letter or digit
    /// (<c>—</c>, <c>--</c>, <c>?</c>, <c>...</c>) and <c>N/A</c>, <c>NA</c>,
    /// <c>TBD</c>, <c>TBA</c>, <c>TBC</c>, <c>Unknown</c>, <c>None</c> and <c>Null</c>.
    /// <para>
    /// A pair is merged while the gap holds the whole word but is narrower than
    /// both labels side by side plus room for one more, not only once they would
    /// touch. The label is then drawn once, centered in the gap, and the pair is
    /// kept on one lane: it does not, by itself, push the next bar onto another
    /// lane (<see cref="StackOnLabelCollision"/>), and a bar overlapping the pair
    /// does not split it. A gap too narrow for the word (touching bars, for
    /// one) merges nothing, so both labels are drawn as they would be without this
    /// option; different labels still stack. Like a collision, this is measured in
    /// pixels and recomputed when the zoom changes, so a gap that grows wide
    /// enough shows both labels again.
    /// </para>
    /// Only the drawing changes: the allocations keep both texts, and so do their
    /// tooltips and accessible names. Defaults to <c>false</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? CollapseMatchingEdgeLabels { get; set; }

    /// <summary>
    /// When <c>true</c>, what is drawn above and below a bar - its
    /// <see cref="BitResourceTimelineBarTexts.TopCenter"/> and
    /// <see cref="BitResourceTimelineBarTexts.BottomCenter"/> texts, its icons
    /// positioned above, below or at the center, and the centered text and icon
    /// of its sections - follows the part of the bar that is in view instead of
    /// staying at the bar's center, so a long bar keeps its labels on screen
    /// wherever it is scrolled to. Its top and bottom start texts are likewise
    /// held in from the start edge of the timeline, and its top and bottom end
    /// texts from its end edge, while the bar reaches past it, and the centered
    /// ones slide between them rather than over them where there is room.
    /// <para>
    /// The labels stay where they are while they are in view and at least
    /// <see cref="BarLabelGap"/> clear of the edge of the timeline, are held that
    /// gap in from the edge while they would come closer to it, and never leave
    /// their bar (or section): once the bar's visible part is too narrow to hold
    /// them, they scroll out of view with its edge. The labels and icons above and
    /// below a bar move together; a label or icon wider than its bar stays
    /// centered without holding the others back. The center icons move between
    /// the icons inside the bar's start and end, and a section's centered content
    /// steps aside for them. The Start and End texts, which are drawn beside the
    /// bar, are not moved, nor are the before and after ones and the
    /// <see cref="BitResourceTimelineAllocation.PlacedTexts"/>; the top and bottom
    /// texts of a section are held within it. With <see cref="AlwaysShowBarTexts"/>, a placed
    /// text above or below a bar leaves the bar's own texts and icons on that side where they
    /// are too, as none may be left out to make room for it. Only the drawing changes: stacking,
    /// tooltips and accessible names are the same either way. Defaults to <c>false</c>.
    /// </para>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? StickyBarLabels { get; set; }

    /// <summary>
    /// When <c>true</c>, the texts of every bar (its <see cref="BitResourceTimelineAllocation.Texts"/> and
    /// <see cref="BitResourceTimelineAllocation.PlacedTexts"/>, and those around its sections) are drawn
    /// at every zoom level, including on bars narrower than <see cref="MinBarWidthForLabels"/>. The texts of a bar too
    /// narrow for them are set side by side, reaching out past its edges.
    /// <para>
    /// Each text stays at its own bar, and is cut off along with it at the edge of the view. Stacking follows its own
    /// options, which count the texts drawn: with <see cref="StackOnLabelCollision"/> (the default), bars whose texts would
    /// collide are moved apart, higher or lower in their row, and <see cref="StackLabelClearance"/> (the default) keeps the
    /// lanes clear of each other's texts, so rows grow as the timeline is zoomed out and more texts share the same width.
    /// Cap them with <see cref="MaxStackLanes"/>. With either of the two off, the texts of different bars may overlap.
    /// </para>
    /// <para>
    /// The texts inside a bar, those of its <see cref="BitResourceTimelineAllocation.Sections"/>, are always drawn too:
    /// one wider than its section, or taller than its bar, is cut off at the edges of the section, showing its beginning.
    /// </para>
    /// <para>
    /// Only the texts are forced: the icons of a bar narrower than <see cref="MinBarWidthForLabels"/> are still left
    /// out, and an icon that leaves a section's text no room, or that would cover one that is cut off, gives way to it.
    /// With <see cref="CollapseMatchingEdgeLabels"/>, a merged label is still drawn once. Defaults to <c>false</c>.
    /// </para>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AlwaysShowBarTexts { get; set; }

    /// <summary>Minimum drawn bar width so very short allocations stay visible, in pixels.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MinBarWidth { get; set; }

    /// <summary>
    /// Minimum main-bar width (in pixels) for its labels and icons to be drawn.
    /// Bars narrower than this skip decorations, keeping dense timelines readable.
    /// <see cref="AlwaysShowBarTexts"/> draws the texts of a narrower bar all the same.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MinBarWidthForLabels { get; set; }

    /// <summary>CSS font shorthand used for bar labels (for example <c>"11px sans-serif"</c>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BarLabelFont { get; set; }

    /// <summary>Gap between a bar and its labels/icons, in pixels.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BarLabelGap { get; set; }

    /// <summary>Default size of the square box a bar icon is drawn within, in pixels.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BarIconSize { get; set; }

    /// <summary>
    /// CSS font shorthand for the date-row labels on the time axis (default <c>"12px sans-serif"</c>).
    /// The component measures the labels in this font to pin them while their day (or week, month,
    /// ...) scrolls past and to pick how far apart they go as the zoom drops, so it must match what
    /// is actually drawn.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DateLabelFont { get; set; }

    /// <summary>CSS font shorthand for the hour-of-day labels on the time axis (default <c>"12px sans-serif"</c>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? HourLabelFont { get; set; }

    /// <summary>CSS font shorthand for leaf resource names in the resource column (default <c>"13px sans-serif"</c>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ResourceLabelFont { get; set; }

    /// <summary>CSS font shorthand for group (parent) resource names (default <c>"bold 13px sans-serif"</c>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ResourceGroupFont { get; set; }

    /// <summary>CSS font shorthand for the group expand/collapse chevron (default <c>"10px sans-serif"</c>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ResourceChevronFont { get; set; }

    /// <summary>Horizontal gap between a group row's chevron and its name, in pixels.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ResourceChevronGap { get; set; }

    /// <summary>Pointer movement (in pixels) before a press becomes a marquee drag rather than a click.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DragThreshold { get; set; }

    /// <summary>Extra pixels around a bar's drawn extent that still register as a hit.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? HitTolerance { get; set; }

    /// <summary>
    /// IANA time zone id the time axis is drawn in - day and hour boundaries and
    /// their labels are computed in this zone (for example <c>"UTC"</c> for
    /// aviation/Zulu time, or <c>"Europe/Berlin"</c>). Left unset it is the
    /// viewer's local zone; once a zone was applied, an empty string returns to the
    /// viewer's (<c>null</c> keeps the zone in force). Allocation times themselves
    /// are absolute instants and are unaffected; only the axis presentation changes.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TimeZone { get; set; }

    /// <summary>
    /// Adds a second hour row to the time axis, in UTC, drawn below the day
    /// labels and above the row that follows <see cref="TimeZone"/> (or the
    /// viewer's local zone). It is rendered exactly like that row - same ticks,
    /// same density, whole-hour labels - but on UTC's hour boundaries, so its
    /// numbers sit shifted horizontally by any minutes in the axis zone's offset
    /// (half an hour's worth for <c>"Asia/Kolkata"</c> at +05:30). Under a
    /// whole-hour offset the two rows tick on the same instants and differ only
    /// in their numbers (an axis at +01:00 ticking every two hours reads 00, 02,
    /// 04 under a UTC row of 23, 01, 03), and with <see cref="TimeZone"/> set to
    /// <c>"UTC"</c> they read the same. The band under the day row is split evenly between them, so
    /// raise <see cref="TimeAxisHeight"/> to give them more room.
    /// Defaults to <c>false</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ShowUtcTime { get; set; }

    /// <summary>
    /// BCP 47 locale (for example <c>"de-DE"</c> or <c>"ja-JP"</c>) used to format
    /// the date-row labels, tooltips and screen-reader announcements. Left unset it is the
    /// viewer's locale; once a locale was applied, an empty string returns to the
    /// viewer's (<c>null</c> keeps the locale in force). Hour ticks stay 24-hour
    /// unless <see cref="Hour12"/> is set. A day is labelled in the locale's own calendar
    /// (a Persian date under <c>"fa-IR"</c>); the months and years the date row marks when
    /// zoomed out are Gregorian ones, so they are labelled as such, in the locale's words
    /// and digits.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Locale { get; set; }

    /// <summary>
    /// First day of the week (Sunday = 0). Left unset it is the week start of
    /// <see cref="Locale"/> (or of the viewer's locale) through <c>Intl.Locale</c>
    /// weekInfo where the browser has it, otherwise Monday.
    /// Applies to week-oriented banding when present and to the weeks the date row marks
    /// when zoomed out; <c>PanByDaysAsync(7)</c> remains a 7-calendar-day step.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DayOfWeek? FirstDayOfWeek { get; set; }

    /// <summary>
    /// When <c>true</c>, hour-row labels use a 12-hour clock (for example
    /// <c>3 PM</c>). Tick positions stay on whole hours. Defaults to <c>false</c>
    /// (00–23).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Hour12 { get; set; }

    /// <summary>
    /// Weekdays shaded as non-working (0 = Sunday … 6 = Saturday). An empty array
    /// turns the weekend wash off; <c>null</c> keeps the days in force (none,
    /// until an instance sets some). Visual only; does not change snap or scale.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? NonWorkingDays { get; set; }

    /// <summary>
    /// Start of working hours, as minutes from local midnight (for example 540 for
    /// 09:00). <c>null</c> keeps the start in force: none, so no off-hour bands are
    /// drawn, until an instance sets one, and the one an earlier instance set
    /// afterwards. A start that is not before <see cref="WorkingHoursEnd"/> (the
    /// two set equal, for example) turns the off-hour bands off again. Visual
    /// only.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? WorkingHoursStart { get; set; }

    /// <summary>
    /// End of working hours, as minutes from local midnight (for example 1020 for
    /// 17:00). <c>null</c> keeps the end in force: none, so no off-hour bands are
    /// drawn, until an instance sets one, and the one an earlier instance set
    /// afterwards. An end that is not after <see cref="WorkingHoursStart"/> (the
    /// two set equal, for example) turns the off-hour bands off again. Visual
    /// only.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? WorkingHoursEnd { get; set; }

    /// <summary>
    /// Maximum stacking lanes per overlapping cluster. Left unset (or <c>0</c>)
    /// it is unlimited; once a maximum was applied, <c>0</c> lifts it again
    /// (<c>null</c> keeps the maximum in force). Extra bars are hidden and a <c>+N</c>
    /// label is drawn at the cluster's trailing edge, or at the end of the view
    /// while that edge is past it; clicking it selects them,
    /// and hovering it lists what is hidden (requires
    /// <see cref="ShowTooltips"/>). Row height is capped at the max-lane stack.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxStackLanes { get; set; }

    /// <summary>
    /// When <c>true</c>, <c>Delete</c> / <c>Backspace</c> on a focused, editable
    /// timeline asks <c>OnAllocationsDeleting</c> then removes the selected (or
    /// focused) bars. Defaults to <c>false</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AllowDelete { get; set; }

    /// <summary>
    /// Horizontal scale in pixels per hour. Left unset it auto-fits exactly one
    /// day to the viewport width; once a scale was applied, <c>0</c> returns to
    /// that auto-fit (<c>null</c> keeps the scale in force). An explicit value is
    /// clamped to <see cref="MinPixelsPerHour"/>/<see cref="MaxPixelsPerHour"/>.
    /// Runtime zoom (the component's zoom methods) overrides this until reset,
    /// or until an instance sets this again.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? PixelsPerHour { get; set; }

    /// <summary>
    /// Lower bound for the scale when zooming, in pixels per hour. Defaults to 0.25; a value that is not positive keeps
    /// that default, and bounds set the wrong way round are swapped.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? MinPixelsPerHour { get; set; }

    /// <summary>
    /// Upper bound for the scale when zooming, in pixels per hour. Defaults to 1200; a value that is not positive keeps
    /// that default, and bounds set the wrong way round are swapped.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? MaxPixelsPerHour { get; set; }

    /// <summary>
    /// Centers the current time in the view as soon as the first data load is
    /// laid out, so a timeline meant to open "at now" does not need a
    /// <c>GoToTodayAsync</c> call after rendering. The "now" line ends up in the
    /// middle of the content area, exactly as that method would leave it, but
    /// without the scroll animation. Only the first load is affected: later
    /// ones leave the viewport where the user left it (see
    /// <see cref="PreserveScrollOnReload"/>). Has no effect when the current
    /// time falls outside the loaded range. Defaults to <c>false</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AutoScrollToNow { get; set; }

    /// <summary>
    /// Keeps a data reload showing what it was showing - the time at the left
    /// edge of the content area and the row at the top - instead of letting a
    /// changed time range, scale or row list move the view. The view is restored
    /// by time and resource id rather than by pixel offset, so it survives a
    /// reload that shifts the overall range or re-orders the rows; if the
    /// anchored row is gone entirely, the vertical position is left as it was.
    /// Defaults to <c>false</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? PreserveScrollOnReload { get; set; }

    /// <summary>
    /// How often (in milliseconds) the "now" indicator is repainted so it keeps
    /// up with the wall clock on a timeline nobody is interacting with.
    /// Defaults to 60000 (once a minute); lower it when the timeline is zoomed
    /// in far enough that a minute is a visible distance. Repaints are skipped
    /// while the tab is hidden and whenever the line would land on the same
    /// pixel, so a short interval costs nothing on a zoomed-out view. Set to
    /// <c>0</c> to stop the ticking entirely.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? NowLineRefreshMs { get; set; }

    /// <summary>
    /// When <c>true</c>, <c>PanByDaysAsync</c> lands the leading edge on a local
    /// midnight: a step of <c>1</c> goes to the start of the next calendar day
    /// in <see cref="TimeZone"/> (or the viewer's zone), and a step of <c>7</c>
    /// to the start of the day a week ahead. DST 23- and 25-hour days count as
    /// one step. When <c>false</c> (the default), each step is exactly 24 hours
    /// and the time of day at the leading edge stays put. A non-null
    /// <c>panToDayStart</c> argument on that method overrides this for the
    /// call.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? PanToDayStart { get; set; }

    /// <summary>
    /// Enables in-timeline editing: allocations can be dragged to move them in time
    /// (and, unless <see cref="AllowResourceChange"/> is <c>false</c>, onto another
    /// resource row) or grabbed near an edge to resize their start/end. Commits
    /// are reported via the component's <c>OnAllocationChanged</c> callback; a
    /// host can refuse one via <c>OnAllocationChanging</c>. Defaults to
    /// <c>false</c> (read-only).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Editable { get; set; }

    /// <summary>
    /// Snap increment (in minutes) applied to a move/resize while editing. Set to
    /// <c>0</c> for continuous (unsnapped) editing. Defaults to 15.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EditSnapMinutes { get; set; }

    /// <summary>
    /// When <c>true</c> (the default), edit snaps land on wall-clock multiples of
    /// <see cref="EditSnapMinutes"/> from local midnight in <see cref="TimeZone"/>
    /// (DST 23- and 25-hour days have fewer or more snap points). Set
    /// <c>false</c> to keep the previous Unix-epoch grid.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SnapToTimeZone { get; set; }

    /// <summary>
    /// Grab zone (in pixels) at each end of a bar within which a drag resizes
    /// that edge rather than moving the whole bar. Defaults to 6.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EditResizeHandlePx { get; set; }

    /// <summary>
    /// Minimum allocation duration (in minutes) a resize can produce, so a bar
    /// cannot be shrunk to nothing. Defaults to 5.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EditMinDurationMinutes { get; set; }

    /// <summary>
    /// Whether a move drag may reassign an allocation to a different resource row.
    /// Defaults to <c>true</c>. Only has an effect while <see cref="Editable"/> is set.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AllowResourceChange { get; set; }

    /// <summary>
    /// Whether two unlocked bars on the same resource may occupy overlapping
    /// time. <c>true</c> (the default) stacks them as today. When <c>false</c>,
    /// a move or resize that would overlap another unlocked bar on that row is
    /// refused (touching end-to-start is still allowed). Locked bars are not
    /// occupancy. Only has an effect while <see cref="Editable"/> is set.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AllowOverlap { get; set; }

    /// <summary>
    /// What a drag on empty content (no bar hit) does while
    /// <see cref="Editable"/> is set. <see cref="BitResourceTimelineEmptyDragAction.Marquee"/>
    /// (the default) rubber-bands. <see cref="BitResourceTimelineEmptyDragAction.Create"/>
    /// draws a new bar; the host must handle <c>OnAllocationCreating</c> and
    /// assign an id. Ctrl/Cmd-drag still marquees.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineEmptyDragAction? EmptyDragAction { get; set; }

    /// <summary>
    /// Whether hovering a bar (mouse/pen) shows a tooltip. The tooltip text is the
    /// allocation's <see cref="BitResourceTimelineAllocation.Tooltip"/> when set,
    /// otherwise a default built from its labels, resource name and time range.
    /// Hovering a <c>+N</c> overflow marker (see <see cref="MaxStackLanes"/>)
    /// lists the bars hidden behind it. Defaults to <c>true</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ShowTooltips { get; set; }

    /// <summary>
    /// Delay (in milliseconds) after the pointer settles on a bar before its
    /// tooltip appears. Defaults to 300. Ignored when <see cref="ShowTooltips"/>
    /// is <c>false</c>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TooltipDelayMs { get; set; }

    /// <summary>
    /// On-demand loading: how many viewport-widths of extra time to fetch on each
    /// side of the visible range when requesting a window (see the component's
    /// <c>LoadAllocationsAsync</c> callback). Larger values fetch more per request
    /// but refetch less often. Defaults to 1.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? WindowBufferFactor { get; set; }

    /// <summary>
    /// On-demand loading: refetch once scrolling/zoom brings the visible range
    /// within this many viewport-widths of the loaded window's edge. Defaults to
    /// 0.25. Should be smaller than <see cref="WindowBufferFactor"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? WindowRefetchThreshold { get; set; }

    /// <summary>
    /// On-demand loading: milliseconds to wait after the last scroll before
    /// checking whether a new window is needed, coalescing bursts. Defaults to 150.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? WindowDebounceMs { get; set; }

    /// <summary>
    /// Which renderer paints the timeline:
    /// <see cref="BitResourceTimelineRendererType.Canvas"/> (the default),
    /// <see cref="BitResourceTimelineRendererType.Svg"/> or
    /// <see cref="BitResourceTimelineRendererType.Html"/>. All renderers share
    /// the same engine, so data, interaction and events behave identically.
    /// Assigning a new Options instance with a different value switches the
    /// renderer at runtime.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineRendererType? Renderer { get; set; }

    /// <summary>
    /// Color overrides. An individual color left <c>null</c> keeps the color in force: the default (or the bit theme's)
    /// on the first apply, and whatever an earlier instance set afterwards.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineColors? Colors { get; set; }

    /// <summary>
    /// Colors the content pane under the grid and bars: column stripes (alternating
    /// days, hours, weeks or shifts), row stripes, per-resource colors and explicit
    /// time bands. <c>null</c> leaves whatever surface was applied before, the same
    /// way other options do; assign an empty
    /// <see cref="BitResourceTimelineSurface"/> to clear it. The non-working
    /// wash, when enabled, paints over this.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineSurface? Surface { get; set; }

    /// <summary>
    /// Colors the vertical time lines and the horizontal resource lines. <c>null</c>
    /// leaves whatever was applied before; assign an empty
    /// <see cref="BitResourceTimelineAxisLines"/> to clear it. Lines left
    /// uncolored keep <see cref="BitResourceTimelineColors.Grid"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineAxisLines? AxisLines { get; set; }

    /// <summary>
    /// Separator bands between resource groups, drawn across the resource column and
    /// the content pane: their height, background, borders and the depth of the groups
    /// they separate. A separator takes room of its own between the rows, so the rows
    /// below it move down. <c>null</c> leaves whatever was applied before; assign an
    /// empty <see cref="BitResourceTimelineGroupSeparators"/> to clear it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BitResourceTimelineGroupSeparators? GroupSeparators { get; set; }
}
