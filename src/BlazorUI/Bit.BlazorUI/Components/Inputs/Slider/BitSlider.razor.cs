using System.Globalization;
using System.Linq.Expressions;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Bit.BlazorUI;

[Flags]
internal enum BitSliderInput { None = 0, Value = 1, Lower = 2, Upper = 4, Track = 8 }

/// <summary>
/// A slider provides a visual indication of adjustable content, as well as the current setting in the total
/// range of content. It can select a single value or a range of two, run horizontally or vertically, fill from
/// either end or from an arbitrary origin, carry marks along its track and a floating label on its thumb, and
/// is a form field that takes part in validation like every other input.
/// </summary>
public partial class BitSlider : BitInputBase<double>
{
    // The raw values of the two native inputs of a ranged slider. They are deliberately not kept sorted:
    // dragging the lower thumb past the upper one swaps which end each input represents, and re-sorting
    // them mid-drag would yank the thumb the pointer is holding back to the other side.
    private double _thumbA;
    private double _thumbB;

    // Whether the live region that announces an error message is rendered (see OnParametersSet).
    private bool _hasLiveRegion;

    // Whether the last pass had to move an end of the range to satisfy the scale or the distance constraints.
    // The correction itself happens in OnParametersSet, but telling the parent about it has to wait for the
    // async half of the lifecycle, since an EventCallback cannot be awaited from the synchronous one.
    private bool _rangeCorrected;

    // The values a correction was last reported for. A parent that does not store what it is told - a one-way
    // binding with a Changed callback that goes nowhere - would otherwise hand the same rejected values back
    // on the render the report itself caused, and the two would keep correcting each other forever.
    private (double Lower, double Upper)? _reportedRange;
    private double? _reportedValue;

    // Whether the change now being handled was produced by a key rather than by the pointer. Snapping to the
    // marks has to tell the two apart: a key is a request to move on, and has to be carried to the next mark
    // however short a Step is against the gap between them, while a pointer belongs at the mark nearest to
    // where it actually is and nowhere further.
    private bool _keyboardChange;

    // Whether that key was one of the larger jumps - a Page key, or an arrow held with Shift - which is
    // re-measured against LargeStep instead of being left at whatever distance the browser chose.
    private bool _largeStepChange;

    // The value a native input has been left holding while it disagrees with the value the component holds.
    // It is rendered for exactly one pass, which is what makes the pass after it a change the diff will carry
    // all the way to the element - see ResyncInputAsync.
    private double? _rawValue;
    private double? _rawA;
    private double? _rawB;
    private double? _rawBar;

    // The inputs a pointer is pressing, each held for as long as its own press lasts. The value of each input is bound,
    // so the renderer compares the value it renders with the one the input's last event carried rather than with the one it
    // rendered last: the render of an earlier step - a round trip behind the pointer or the keys - writes nothing over
    // the step the input has taken since. What the component makes of a step can still differ from it (a snap to a
    // mark, a constraint), and that is not written to an input under the pointer either: WebKit fires no change event
    // at the release of a range input whose value was written after the last move of the drag, so OnChangeEnd would be
    // lost there. Each pressed input is rendered with the value its last event carried until its press is over, which
    // writes nothing; nothing is drawn from it in the meantime, since the thumbs follow the value the component holds.
    // The presses of the inputs end apart (two fingers on the two thumbs), and the end of one - with the render it
    // causes - hands back its own input alone, so the other is never written to while it is still pressed.
    // A press released off the input can reach it with neither a pointerup nor a change, so the values the press itself
    // last left the slider on are kept as well: once they have moved by anything else - a value pushed in by the parent
    // above all - the press is over, and the hold is let go of (see GetRenderedValueAttributes).
    private SliderPress? _press;
    // Set while an input event of the press is handled, whose renders are the press's own (see BeginInput).
    private bool _handlingPressInput;

    // The keydown handler exists only to note where the next change is coming from, and a render per keystroke
    // for a flag nothing is drawn from would double the round trips of every arrow key. Bound to a receiver
    // that is not the component, it does not go through ComponentBase and so does not re-render: the input
    // event that follows is what changes the value, and it renders the way it always did.
    // The same for the pointer, which has to clear what a key left behind: a key that moves nothing - an
    // ArrowRight already at the end of the scale - produces no input event to clear the flag on, and the drag
    // that came after it would then be snapped to the marks as if it were a keystroke.
    // One set per input, since a press is held and let go of per input (see _press). The end of a press
    // re-renders, which is what writes into its input the value the press held back.
    private InputHandlers _valueHandlers;
    private InputHandlers _lowerHandlers;
    private InputHandlers _upperHandlers;

    // The draggable band is a range input like the others, so pressing it focuses it - and it is the one input
    // of the three that is deliberately outside the accessibility tree. Focus left standing there would go on
    // moving the whole range on every arrow key with nothing to announce it, so the press is remembered here
    // and the focus handed back to a thumb as soon as it ends.
    private bool _bandPressed;
    private EventCallback<PointerEventArgs> _onTrackPointerDown;
    private EventCallback<PointerEventArgs> _onTrackPointerEnd;

    // The marks themselves, the values they sit at - sorted and deduplicated - and the style placing each. They are
    // looked up several times a render and again on every step of a drag, and building a series of up to two hundred
    // of them that many times a second is work nothing asked for. The marks are drawn from the parameters alone, so the
    // caches live as long as what they are drawn from does: a parameter set that leaves the scale, its formatting and
    // the given marks as they were (_scaleKey, _givenMarks) keeps them, and a parent rendering for reasons of its own
    // rebuilds nothing.
    private List<BitSliderMark>? _marks;
    private List<double>? _markValues;
    private string[]? _markStyles;
    private ScaleKey _scaleKey;

    // The marks handed in, field by field, taken once per parameter set - the one time an IEnumerable handed to Marks
    // is enumerated. A page may edit a mark in place and hand the same list back, which the fields still tell apart.
    // The second list is the previous one's storage, reused for the next take.
    private List<MarkSnapshot>? _givenMarks;
    private List<MarkSnapshot>? _takenMarks;

    // The width the value labels hold open, counted in characters of the longest text the scale reads. A
    // label that grows with the number it carries - 9 to 10, 99 to 100 - resizes the track it stands beside,
    // which moves the rail out from under the very thumb being dragged and shifts a vertical slider sideways
    // as it is used. Holding the widest text open is what keeps the geometry still.
    private int? _valueChars;

    private ElementReference _lowerInputRef;
    private ElementReference _upperInputRef;



    /// <summary>
    /// Gets or sets the cascading parameters for the slider component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple slider components
    /// through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitSliderParams.ParamName)]
    public BitSliderParams? CascadingParameters { get; set; }



    /// <summary>
    /// A description of the Slider for the benefit of screen readers, beyond the name its label already gives it.
    /// </summary>
    /// <remarks>
    /// It is rendered into a visually hidden element of its own that every thumb references through its
    /// <c>aria-describedby</c> attribute, so it is announced after the name and the value rather than becoming
    /// part of the name. Use it for what a label has no room to say: the unit a bare number is in, the rule the
    /// value has to satisfy, or what the thing the slider controls actually does.
    /// </remarks>
    [Parameter] public string? AriaDescription { get; set; }

    /// <summary>
    ///  A text description of the Slider number value for the benefit of screen readers.
    ///  This should be used when the Slider number value is not accurately represented by a number.
    /// </summary>
    /// <remarks>
    /// The returned text becomes the <c>aria-valuetext</c> of every thumb, which is what a screen reader
    /// announces in place of the raw number - "Medium" instead of "2", or "12:30" instead of "750".
    /// </remarks>
    [Parameter] public Func<double, string>? AriaValueText { get; set; }

    /// <summary>
    /// If true, the slider automatically receives focus when the page renders
    /// (rendered as the <c>autofocus</c> attribute of the first input).
    /// </summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitSlider.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitSliderClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the slider, applied to the filled part of the track and to the thumbs.
    /// The unfilled part of the track stays neutral whichever color is picked.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Slider-*</c> accent variables (the color and its hover, active and
    /// focus colors, the active mark color and the thumb label colors); left unset, the slider is primary unless
    /// those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The default lower value of the ranged Slider, used when <see cref="LowerValue"/> is not bound.
    /// </summary>
    [Parameter] public double? DefaultLowerValue { get; set; }

    /// <summary>
    /// The default upper value of the ranged Slider, used when <see cref="UpperValue"/> is not bound.
    /// </summary>
    [Parameter] public double? DefaultUpperValue { get; set; }

    /// <summary>
    /// Lets the filled band between the two thumbs of a ranged Slider be dragged bodily, so the whole range
    /// travels at once and keeps the width it had.
    /// </summary>
    /// <remarks>
    /// It is what a window over a scale wants - a price bracket nudged up as a whole, a span of hours moved
    /// to later in the day - where dragging one end and then the other is two moves for what the user thinks
    /// of as one. The band takes the presses that land strictly between the two thumbs, so the thumbs
    /// themselves stay grabbable and a band narrower than a thumb simply has nothing to take hold of; that
    /// also means a press on the band drags the range instead of sending the nearer thumb there. The two ends
    /// keep their distance while they travel, so every range constraint is satisfied throughout, and the band
    /// stops when the leading end reaches the end of the scale. A slider drawing no fill still has the same
    /// stretch of rail between its thumbs to be dragged by, where the grab cursor is what says so.
    /// </remarks>
    [Parameter] public bool DraggableTrack { get; set; }

    /// <summary>
    /// A line under the Slider saying why its value was rejected, which marks it invalid in the same way
    /// <see cref="Invalid"/> does and is announced the moment it shows up rather than only on the next focus.
    /// </summary>
    /// <remarks>
    /// It is meant for a rejection the app itself knows about - a server that refused the value, a rule spanning
    /// two fields. A Slider inside an <c>EditForm</c> already gets its messages from the cascading EditContext,
    /// which <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it is
    /// set - or the <c>ValidationMessage</c> component shows wherever the page puts it. A ranged Slider has one
    /// message for the pair, which both of its thumbs are described by.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the Slider the moment the
    /// rejection shows up - in place of the default "Invalid input" for a template, and only when it is set for
    /// the forced state, whose reason is usually explained (and announced) elsewhere - and every thumb references
    /// it through its aria-describedby attribute, so the same reason is read out on every later focus too.
    /// A plain <see cref="ErrorMessage"/> is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a template
    /// switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// Custom content of the error message, replacing the plain <see cref="ErrorMessage"/> text and marking the
    /// Slider invalid in the same way.
    /// </summary>
    /// <remarks>
    /// It replaces the message for a screen reader as well: a template is free to render anything at all, so the
    /// live region announces <see cref="ErrorMessageAriaLabel"/> for it, or a bare "Invalid input" when that is not
    /// set - never the plain <see cref="ErrorMessage"/> it hides.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Builds the text of every label the Slider draws - the ones beside the track, the ones under the marks
    /// and the floating one on the thumb - from the value they stand for.
    /// </summary>
    /// <remarks>
    /// This is what a scale whose numbers are not what they mean needs: minutes shown as "12:30", bytes as
    /// "1.5 MB", a step index as the word it stands for. It takes precedence over <see cref="ValueFormat"/>,
    /// which covers the far more common case of a plain numeric format, and it is also what
    /// <see cref="AriaValueText"/> falls back to when no separate spoken form is given.
    /// </remarks>
    [Parameter] public Func<double, string>? GetValueText { get; set; }

    /// <summary>
    /// Marks the value of the Slider as invalid, giving a value rejected by something other than the cascading
    /// EditContext - a server, a rule of the app, a validator of its own - the same look and the same
    /// <c>aria-invalid</c> attribute, on every thumb, that a failing data annotation gives it.
    /// </summary>
    /// <remarks>
    /// A Slider failing its own validation stays invalid regardless of this parameter. Pair it with
    /// <see cref="ErrorMessage"/> to say what is wrong; a message on its own already implies this state.
    /// On its own it says nothing more to a screen reader unless <see cref="ErrorMessageAriaLabel"/> gives it a
    /// reason to announce.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// Fills the track from the far end instead of from the near one, so the highlighted part is what lies
    /// beyond the value rather than what lies before it. A ranged slider inverts into the two outer
    /// segments, leaving the span between the thumbs unfilled.
    /// </summary>
    /// <remarks>
    /// Inverting is moving the origin of the fill to the far end of the scale, so an <see cref="Origin"/> named
    /// outright - or attached to zero by <see cref="OriginFromZero"/> - is the one that stands, and inverting
    /// a single-value slider on top of it has nothing left to move.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Inverted { get; set; }

    /// <summary>
    /// Description label of the Slider.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// Replaces the plain text <see cref="Label"/> of the Slider with custom content.
    /// </summary>
    [Parameter] public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// The distance the larger keyboard jumps cover: <c>Page Up</c> and <c>Page Down</c>, and an arrow key
    /// held with <c>Shift</c>. It defaults to whatever the browser does on its own.
    /// </summary>
    /// <remarks>
    /// The slider pattern asks for a jump longer than a single <see cref="Step"/>, and a native range input
    /// does provide one on the Page keys - but each browser measures it differently and none of them makes
    /// anything of Shift, so a scale that wants a jump of a stated size has to name it. Setting this both
    /// pins the Page keys to that distance and gives Shift with an arrow key the same reach, without taking
    /// anything else off the keyboard: the arrows still move by a Step and Home and End still go to the ends
    /// of the scale. A jump is held inside the same bounds every other move is, and lands on a mark like
    /// every other move while <see cref="RestrictToMarks"/> is on.
    /// </remarks>
    [Parameter] public double? LargeStep { get; set; }

    /// <summary>
    /// The accessible name of the lower thumb of a ranged slider. Without it both thumbs are named after
    /// the slider as a whole, which leaves a screen reader user unable to tell them apart.
    /// </summary>
    [Parameter] public string? LowerAriaLabel { get; set; }

    /// <summary>
    /// The lower value of the ranged Slider.
    /// </summary>
    [Parameter, TwoWayBound]
    public double LowerValue { get; set; }

    /// <summary>
    /// Replaces the text under every mark with content of your own, built from the mark it belongs to.
    /// </summary>
    /// <remarks>
    /// It is what a scale whose stops are not words wants - a row of faces for a satisfaction scale, an icon
    /// per tier, a value set over a caption. The mark itself is the context, so the template can read both the
    /// value and whatever label that mark was given. Setting it is enough to ask for the marks, it labels every
    /// one of them rather than only the ones carrying a label of their own, and it takes precedence over both
    /// those labels and the numbers <see cref="ShowMarkLabels"/> writes.
    /// </remarks>
    [Parameter] public RenderFragment<BitSliderMark>? MarkLabelTemplate { get; set; }

    /// <summary>
    /// The marks drawn along the track of the Slider, each optionally carrying a label under it.
    /// Marks outside the Min..Max range are skipped. Setting this takes precedence over <see cref="ShowMarks"/>.
    /// </summary>
    [Parameter] public IEnumerable<BitSliderMark>? Marks { get; set; }

    /// <summary>
    /// The interval between the generated marks. It defaults to the <see cref="Step"/>, which is the right
    /// choice for a coarse slider but far too dense for a fine one: a 0..1000 slider stepping by 1 wants its
    /// marks every 100, not every 1.
    /// </summary>
    /// <remarks>
    /// It only spaces the marks something else asks for - <see cref="ShowMarks"/>, <see cref="ShowMarkLabels"/>
    /// or <see cref="MarkLabelTemplate"/> - rather than asking for them itself. Marks are also what
    /// <see cref="RestrictToMarks"/> snaps to, so an interval set ahead of time would otherwise quietly turn a
    /// slider stepping freely into one that only stops at the marks.
    /// </remarks>
    [Parameter] public double? MarkStep { get; set; }

    /// <summary>
    /// The max value of the Slider.
    /// </summary>
    [Parameter] public double Max { get; set; } = 10;

    /// <summary>
    /// The largest distance the two thumbs of a ranged slider are allowed to be apart. A thumb dragged far
    /// enough to stretch the range past it stops there instead, and a pair that starts wider than this is
    /// narrowed to fit. Setting it also stops the thumbs from crossing, since a largest distance between them
    /// is only meaningful for an ordered pair. It is held at or above <see cref="MinRange"/>, so a pair of
    /// limits that contradict each other leaves the smallest distance in charge rather than locking the
    /// slider up.
    /// </summary>
    [Parameter] public double? MaxRange { get; set; }

    /// <summary>
    /// The min value of the Slider.
    /// </summary>
    [Parameter] public double Min { get; set; }

    /// <summary>
    /// The smallest distance the two thumbs of a ranged slider are allowed to be apart, which is what keeps
    /// a range from collapsing onto a single value. Any value above zero also stops the thumbs from crossing,
    /// and a pair that starts closer together than this is widened to fit. A negative value is no distance
    /// at all rather than a licence to overlap.
    /// </summary>
    [Parameter] public double MinRange { get; set; }

    /// <summary>
    /// Leaves the track unfilled, so the slider is a bare rail with a thumb on it rather than a bar that
    /// grows. It is what a value with no sense of "how much" wants - a hue, a position, a seek point - and
    /// it also turns off the highlighting of the marks the fill would otherwise have reached.
    /// </summary>
    [Parameter] public bool NoFill { get; set; }

    /// <summary>
    /// Stops the two thumbs of a ranged slider from crossing over each other, so the lower one can never be
    /// dragged past the upper one and back.
    /// </summary>
    [Parameter] public bool NoSwap { get; set; }

    /// <summary>
    /// Callback for when the interaction that changes the value of the Slider ends - the pointer is released
    /// or the focus leaves after a keyboard change - rather than on every step along the way.
    /// This is where an expensive reaction to the value belongs.
    /// </summary>
    [Parameter] public EventCallback<double> OnChangeEnd { get; set; }

    /// <summary>
    /// Callback for when a thumb of the Slider receives the focus.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusIn { get; set; }

    /// <summary>
    /// Callback for when a thumb of the Slider loses the focus.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusOut { get; set; }

    /// <summary>
    /// Callback for when the range of a ranged Slider changes. This is called on every individual step.
    /// </summary>
    [Parameter] public EventCallback<BitSliderRangeValue> OnRangeChange { get; set; }

    /// <summary>
    /// Callback for when the interaction that changes the range of a ranged Slider ends,
    /// rather than on every step along the way.
    /// </summary>
    [Parameter] public EventCallback<BitSliderRangeValue> OnRangeChangeEnd { get; set; }

    /// <summary>
    /// The value the filled part of the track grows out of, instead of the near end of the track. A value
    /// outside the Min..Max range is held to it, and <see cref="OriginFromZero"/> is the shorthand for
    /// putting it at zero. It has no effect on a ranged slider, whose fill already has two ends of its own.
    /// </summary>
    [Parameter] public double? Origin { get; set; }

    /// <summary>
    /// Attaches the origin of the filled part of the track to zero, so that the fill grows out of zero in
    /// whichever direction the value lies. It is shorthand for setting <see cref="Origin"/> to 0, and like
    /// it, the origin is held inside the Min..Max range.
    /// </summary>
    [Parameter] public bool OriginFromZero { get; set; }

    /// <summary>
    /// Lets a thumb of a ranged slider push the other one along instead of stopping against it, so a range
    /// held apart by <see cref="MinRange"/> (or merely ordered by <see cref="NoSwap"/>) can be slid across
    /// the whole scale from either of its ends rather than having to be dragged one thumb at a time.
    /// </summary>
    /// <remarks>
    /// The pushed end stops at the end of the scale, and the pushing one comes to rest beside it. Pushing and
    /// crossing are opposites, so a pushable slider keeps its thumbs on their own sides whatever
    /// <see cref="NoSwap"/> says, and it has nothing to do until there is a distance to keep between them.
    /// </remarks>
    [Parameter] public bool Pushable { get; set; }

    /// <summary>
    /// If ranged is true, display two thumbs that allow the lower and upper bounds of a range to be selected.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Ranged { get; set; }

    /// <summary>
    /// The range value of the Slider. Use this parameter to get or set both the LowerValue and the UpperValue at once.
    /// </summary>
    [Parameter, TwoWayBound]
    public BitSliderRangeValue? RangeValue
    {
        get => new(LowerValue, UpperValue);
        set
        {
            if (value is null) return;

            LowerValue = value.Lower;
            UpperValue = value.Upper;
        }
    }

    /// <summary>
    /// Gets or sets an expression that identifies the bound <see cref="RangeValue"/>, which is what lets a
    /// ranged Slider take part in the validation of an EditForm the way a single-value one already does.
    /// </summary>
    /// <remarks>
    /// It is filled in by <c>@bind-RangeValue</c> itself, so a ranged slider bound that way is validated
    /// against the annotations of the property it is bound to, reports every move of a thumb to the
    /// EditContext, and repaints itself while the pair is invalid. The two ends bound separately through
    /// LowerValue and UpperValue are two properties rather than one field, and are validated on submit
    /// through the model rather than as a field of their own.
    /// </remarks>
    [Parameter] public Expression<Func<BitSliderRangeValue?>>? RangeValueExpression { get; set; }

    /// <summary>
    /// Restricts the values the user can pick to the marks alone, so the thumb jumps from one mark to the
    /// next instead of moving by the <see cref="Step"/> in between them.
    /// </summary>
    /// <remarks>
    /// This is what turns an irregular scale - a set of named tiers, or a series that grows by tens and then
    /// by hundreds - into something the pointer and the keyboard can both land on exactly. It constrains only
    /// what the user can pick: a value bound from elsewhere is always drawn where it actually is.
    /// It has no effect while there are no marks to snap to.
    /// </remarks>
    [Parameter] public bool RestrictToMarks { get; set; }

    /// <summary>
    /// Writes each mark's own value underneath it, formatted the same way the value of the slider is.
    /// Setting it is enough to ask for the marks as well, and a mark handed to <see cref="Marks"/> with a
    /// label of its own keeps that label rather than its number.
    /// </summary>
    [Parameter] public bool ShowMarkLabels { get; set; }

    /// <summary>
    /// Draws a mark at every <see cref="MarkStep"/> (or every <see cref="Step"/> when that is not set) along
    /// the track. Setting <see cref="Marks"/> explicitly takes precedence over this, and either of
    /// <see cref="ShowMarkLabels"/> and <see cref="MarkLabelTemplate"/> asks for the same series without it.
    /// </summary>
    [Parameter] public bool ShowMarks { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the <see cref="BitInputBase{TValue}.Value"/>,
    /// or the <see cref="RangeValue"/> of a ranged Slider - under the Slider, where <see cref="ErrorMessage"/> goes, so
    /// an <c>EditForm</c> needs no <c>ValidationMessage</c> component beside it. Every thumb references them through its
    /// aria-describedby attribute, so they are read out whenever a thumb takes the focus.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it is
    /// set. Unlike an ErrorMessage, the messages are not announced through the live region of the Slider: a submit
    /// validates every field of the form at once, and a message from each of them read out in a row would bury the
    /// form under its own errors - the field that takes the focus says what is wrong with it. A Slider that validates
    /// nothing (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none, and neither does a
    /// ranged one bound through <see cref="LowerValue"/> and <see cref="UpperValue"/>, which are two properties rather
    /// than one field.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// Whether to show the value beside the Slider.
    /// </summary>
    [Parameter] public bool ShowValue { get; set; } = true;

    /// <summary>
    /// Size of the Slider, which scales its track, thumbs and labels together.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Slider-*</c> size variables (thumb size, rail size, length and the
    /// font sizes); left unset, the slider is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Additional html attributes for the Slider box, the element the track and the inputs are laid inside of.
    /// </summary>
    [Parameter] public Dictionary<string, object>? SliderBoxHtmlAttributes { get; set; }

    /// <summary>
    /// The difference between the two adjacent values of the Slider. Values of zero or below fall back to 1.
    /// </summary>
    [Parameter] public double Step { get; set; } = 1;

    /// <summary>
    /// Custom CSS styles for different parts of the BitSlider.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitSliderClassStyles? Styles { get; set; }

    /// <summary>
    /// Decides when the floating label that rides along with the thumb is shown: never (the default),
    /// while the slider is hovered, dragged or focused, or always.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitSliderThumbLabel? ThumbLabel { get; set; }

    /// <summary>
    /// Replaces the text of the floating label that rides along with the thumb with custom content, built
    /// from the value that thumb stands for. It is only rendered while <see cref="ThumbLabel"/> asks for the
    /// label at all, and a ranged slider renders it once per thumb.
    /// </summary>
    [Parameter] public RenderFragment<double>? ThumbLabelTemplate { get; set; }

    /// <summary>
    /// The accessible name of the upper thumb of a ranged slider. Without it both thumbs are named after
    /// the slider as a whole, which leaves a screen reader user unable to tell them apart.
    /// </summary>
    [Parameter] public string? UpperAriaLabel { get; set; }

    /// <summary>
    /// The upper value of the ranged Slider.
    /// </summary>
    [Parameter, TwoWayBound]
    public double UpperValue { get; set; }

    /// <summary>
    /// Custom format for the displayed value of the Slider, applied to the value labels, the mark labels
    /// and the floating thumb labels alike. It is a standard or custom .NET numeric format string.
    /// </summary>
    [Parameter] public string? ValueFormat { get; set; }

    /// <summary>
    /// Whether to render the slider vertically.
    /// </summary>
    /// <remarks>
    /// A vertical slider has no length of its own to inherit, so it is given one through the
    /// <c>--bit-Slider-length</c> CSS variable, which defaults to 12rem and can be changed per instance
    /// (<c>Style="--bit-Slider-length: 20rem"</c>) or globally.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Vertical { get; set; }



    /// <summary>
    /// The reference to the lower input of a ranged slider, which is also the input a single-value slider renders.
    /// </summary>
    public ElementReference SliderInputElement => _lowerInputRef;

    /// <summary>
    /// The reference to the upper input of a ranged slider. It is the reference to the single input of a
    /// slider that is not ranged, since that slider has no upper end of its own.
    /// </summary>
    public ElementReference UpperSliderInputElement => Ranged ? _upperInputRef : _lowerInputRef;

    /// <summary>
    /// Gives focus to the upper thumb of a ranged slider, which <see cref="BitInputBase{TValue}.FocusAsync()"/>
    /// cannot reach: it is pointed at the single tab stop of a plain slider, and so at the lower thumb of a
    /// ranged one.
    /// </summary>
    /// <param name="preventScroll">Whether to leave the page where it is instead of scrolling the thumb into view.</param>
    public ValueTask FocusUpperAsync(bool preventScroll = false) => UpperSliderInputElement.FocusAsync(preventScroll);



    protected override string RootElementClass => "bit-sld";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(ReadOnly, "bit-sld-rdl");

        parts.Add(Disabled is false && Required, "bit-sld-req");

        parts.Add(Inverted, "bit-sld-ivt");

        parts.Add(Ranged, "bit-sld-rgd");

        // The composite class is kept beside the two simple ones so stylesheets written against the
        // previous markup keep matching the same elements.
        parts.Add($"bit-sld-{(Ranged ? "rgd-" : null)}{(Vertical ? "vrt" : "hrz")}");

        if (Ranged)
        {
            parts.Add($"bit-sld-{(Vertical ? "vrt" : "hrz")}");
        }

        parts.Add(ThumbLabel switch
        {
            BitSliderThumbLabel.Auto => "bit-sld-tla",
            BitSliderThumbLabel.On => "bit-sld-tlo",
            _ => string.Empty
        });

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-Slider-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-sld"));

        parts.Add(BitCssClasses.Size(Size, "bit-sld"));
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        // The cascade is applied here as well as in OnParametersSet, because the defaults of an unbound slider
        // are picked exactly once - right below - and which ones those are depends on Ranged, which a cascade
        // is as free to set as the markup is.
        CascadingParameters?.UpdateParameters(this);

        _valueHandlers = CreateInputHandlers(BitSliderInput.Value);
        _lowerHandlers = CreateInputHandlers(BitSliderInput.Lower);
        _upperHandlers = CreateInputHandlers(BitSliderInput.Upper);
        _onTrackPointerDown = EventCallback.Factory.Create<PointerEventArgs>(new object(), HandleOnTrackPointerDown);
        _onTrackPointerEnd = EventCallback.Factory.Create<PointerEventArgs>(new object(), HandleOnTrackPointerEndAsync);

        // The default of an unbound ranged slider is applied here rather than in OnParametersSet, so that a
        // later re-render with the same parameters cannot undo what the user has done since.
        if (Ranged)
        {
            // RangeValue carries both ends at once, so a slider given one is not an unbound slider looking
            // for a default - the defaults would silently overwrite half of what it was handed.
            if (RangeValueHasBeenSet is false)
            {
                if (LowerValueHasBeenSet is false && DefaultLowerValue.HasValue)
                {
                    LowerValue = DefaultLowerValue.Value;
                }

                if (UpperValueHasBeenSet is false && DefaultUpperValue.HasValue)
                {
                    UpperValue = DefaultUpperValue.Value;
                }
            }
        }
        else
        {
            SetDefaultValue();
        }

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        // Before anything is read off the parameters, since the cascade fills in the ones the markup left unset -
        // the scale, the step and the marks among them, all of which the caches below and the normalization
        // after it are built from.
        CascadingParameters?.UpdateParameters(this);

        // The live region is only rendered for a slider that is wired to say something through it - one whose
        // ErrorMessage, ErrorMessageTemplate or ErrorMessageAriaLabel is written at all, even as a null for now -
        // so a form full of plain sliders does not carry an empty live region per slider. A label a BitParams hands
        // down is not written by the markup, yet it is said out of the region the moment Invalid turns on, so
        // holding one wires the slider too. Once there it stays, since it has to be on the page before the text
        // that is meant to be announced out of it.
        // A text a BitParams hands down before there is a region is held back until the region is on the page.
        _hasLiveRegion = _hasLiveRegion
                         || HasNotBeenSet(nameof(ErrorMessage)) is false
                         || HasNotBeenSet(nameof(ErrorMessageTemplate)) is false
                         || HasNotBeenSet(nameof(ErrorMessageAriaLabel)) is false
                         || HoldLiveText(LiveText)
                         || ErrorMessageAriaLabel.HasValue();

        var scaleKey = new ScaleKey(Min, Max, Step, MarkStep, ShowMarks, ShowMarkLabels, MarkLabelTemplate is not null, Vertical,
                                    GetValueText, ValueFormat, CultureInfo.CurrentCulture);

        if (TakeGivenMarks() || scaleKey != _scaleKey)
        {
            _scaleKey = scaleKey;
            _marks = null;
            _markValues = null;
            _markStyles = null;
            _valueChars = null;
        }
        else if (GetValueText is not null)
        {
            // The texts it writes may read anything of the page, and it equals the one before whenever its method and target
            // do, whatever it reads: the labels are written and measured again with every pass. Where the marks sit is not.
            _marks = null;
            _valueChars = null;
        }

        if (Ranged)
        {
            // Held inside the range the parameters describe, and ordered, before anything is drawn from them.
            var lower = ClampValue(LowerValue);
            var upper = ClampValue(UpperValue);

            if (lower > upper)
            {
                (lower, upper) = (upper, lower);
            }

            (lower, upper) = NormalizeRange(lower, upper);

            // A pair that had to be moved is a pair the parent is now holding a different value for, so the
            // correction is reported back to it below rather than kept to ourselves - otherwise a bound range
            // would silently disagree with the one the slider is drawing. Each incoming pair is reported on
            // only once, so a parent that keeps handing the same rejected pair back is answered once as well.
            var incoming = (LowerValue, UpperValue);

            if (lower != LowerValue || upper != UpperValue)
            {
                _rangeCorrected = _reportedRange != incoming;
                _reportedRange = incoming;
            }
            else
            {
                _rangeCorrected = false;
                _reportedRange = null;
            }

            LowerValue = lower;
            UpperValue = upper;

            // The two inputs are re-seeded from the values, keeping whichever of them currently holds the
            // upper end: a crossed pair stays crossed, so the thumb under the pointer is not sent flying to
            // the other side halfway through a drag.
            if (_thumbA > _thumbB)
            {
                _thumbA = upper;
                _thumbB = lower;
            }
            else
            {
                _thumbA = lower;
                _thumbB = upper;
            }

            ApplyGroupAttributes();
        }

        base.OnParametersSet();
    }

    /// <summary>
    /// Wraps the two ends of a ranged slider in a named group, which is what the WAI-ARIA multi-thumb pattern
    /// asks for: without one a screen reader user meets two sliders with no word for what the pair selects
    /// together. A single-value slider is one control and needs no group around it.
    /// </summary>
    /// <remarks>
    /// The attributes are merged into <see cref="BitComponentBase.HtmlAttributes"/> rather than written onto the
    /// root element, so that an explicit role or name passed to the slider still wins. An attribute written after
    /// a splat overrides it even when its value is null, which would silently drop the one the caller supplied.
    /// The dictionary is emptied and refilled on every parameter set, so nothing outlives the pass that added it.
    /// </remarks>
    private void ApplyGroupAttributes()
    {
        HtmlAttributes.TryAdd("role", "group");

        // Either one names the group, so a caller who supplied one is not given a second name beside it.
        if (HtmlAttributes.ContainsKey("aria-label") || HtmlAttributes.ContainsKey("aria-labelledby")) return;

        if (AriaLabel.HasValue())
        {
            HtmlAttributes["aria-label"] = AriaLabel!;
        }
        else if (Label.HasValue() || LabelTemplate is not null)
        {
            // The caption a sighted reader is given, which is also what the thumbs borrow their names from.
            HtmlAttributes["aria-labelledby"] = $"{_Id}-label";
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        if (Ranged)
        {
            if (_rangeCorrected)
            {
                _rangeCorrected = false;

                await NotifyRangeAsync(LowerValue, UpperValue);
            }
        }
        else
        {
            var incoming = CurrentValue;
            var clamped = ClampValue(incoming);

            if (clamped != incoming)
            {
                // A one-way bound value has nobody to notify, so it is corrected locally instead. Assigning
                // CurrentValue is avoided here as well, since its setter drops the write while Disabled is true.
                if (InvalidValueBinding())
                {
                    Value = clamped;
                }
                else if (_reportedValue != incoming)
                {
                    // Reported once per rejected value, so a parent that hands the same one back on the render
                    // this report causes does not start an endless exchange of corrections.
                    _reportedValue = incoming;

                    await SetCurrentValueAsync(clamped);
                }
                else
                {
                    Value = clamped;
                }
            }
            else
            {
                _reportedValue = null;
            }
        }

        await base.OnParametersSetAsync();
    }

    protected override void OnAfterRender(bool firstRender)
    {
        // FocusAsync is pointed at the input that carries the value of a plain slider, and at the lower one
        // of a ranged slider, which is the first of its two tab stops.
        InputElement = _lowerInputRef;

        base.OnAfterRender(firstRender);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The autofocus attribute is only honoured while the browser is parsing the document, which is never
        // when the markup arrives from an interactive render - so the attribute alone covers the statically
        // rendered page and nothing else. The focus is moved here for the rest.
        if (firstRender && AutoFocus && Disabled is false)
        {
            await _lowerInputRef.FocusSafelyAsync();
        }
    }

    /// <summary>
    /// The field a ranged slider reports to is the pair it selects, not the single value it never moves.
    /// </summary>
    /// <remarks>
    /// The parameters of the component itself are already assigned by the time this runs - the generated
    /// SetParametersAsync fills them in before handing over to the base one - so both Ranged and the
    /// expression are available to decide with.
    /// </remarks>
    protected override void CreateFieldIdentifier()
    {
        if (Ranged && RangeValueExpression is not null)
        {
            CreateFieldIdentifier(RangeValueExpression, typeof(BitSliderRangeValue));
            return;
        }

        base.CreateFieldIdentifier();
    }

    // The value travels through a native range input, whose value attribute is only ever read and written in
    // the invariant format - a "0,5" produced by a comma-decimal culture would be rejected outright by the
    // browser - so both directions of the conversion are pinned to it.
    protected override string? FormatValueAsString(double value) => value.ToString(CultureInfo.InvariantCulture);

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out double result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedValue))
        {
            result = parsedValue;
            parsingErrorMessage = null;
            return true;
        }

        result = default;
        parsingErrorMessage = $"The {DisplayName ?? FieldIdentifier.FieldName} field is not valid.";
        return false;
    }



    /// <summary>
    /// The lower end of the scale. A Min above the Max would make the whole geometry run backwards, so the
    /// pair is read in order rather than taken literally.
    /// </summary>
    private double _Min => Math.Min(Min, Max);

    /// <summary>
    /// The upper end of the scale.
    /// </summary>
    private double _Max => Math.Max(Min, Max);

    /// <summary>
    /// The distance the whole scale covers, which is what every position along the track is measured against.
    /// </summary>
    private double _Range => _Max - _Min;

    /// <summary>
    /// The size of a single step. A step of zero or below would let the browser fall back to its own default
    /// silently, so it is brought back to the documented 1 here instead.
    /// </summary>
    private double _Step => Step > 0 ? Step : 1;

    /// <summary>
    /// The value the fill of a single-value slider grows out of: the explicit Origin, then zero when the
    /// origin is attached to it, and otherwise the end of the track the fill normally starts from - which
    /// an inverted slider moves to the other end.
    /// </summary>
    private double _Origin
    {
        get
        {
            if (Origin.HasValue) return ClampValue(Origin.Value);

            if (OriginFromZero) return ClampValue(0);

            return Inverted ? _Max : _Min;
        }
    }

    /// <summary>
    /// The smallest distance to hold between the two thumbs. A negative one is no distance at all rather
    /// than a licence to overlap, which is what taking it literally in the bounds of the inputs would mean.
    /// </summary>
    private double _MinRange => MinRange > 0 ? MinRange : 0;

    /// <summary>
    /// The largest distance to allow between the two thumbs, held above the smallest one: a pair of limits
    /// that contradict each other would otherwise hand an input a min above its own max.
    /// </summary>
    private double? _MaxRange => MaxRange.HasValue ? Math.Max(_MinRange, Math.Max(0, MaxRange.Value)) : null;

    /// <summary>
    /// The distance one of the larger keyboard jumps covers, which falls back to a single step so that a
    /// jump of nothing at all can never leave a key doing nothing.
    /// </summary>
    private double _LargeStep => LargeStep is > 0 ? LargeStep.Value : _Step;

    /// <summary>
    /// Whether the two thumbs of a ranged slider are kept apart, which is what turns off their ability to
    /// cross: any distance to hold between them makes crossing meaningless.
    /// </summary>
    private bool _IsConstrained => NoSwap || _MinRange > 0 || _MaxRange.HasValue;

    /// <summary>
    /// Whether the filled band between the two thumbs is draggable as a whole. A band of no width has no
    /// room to be pressed on, and one that already covers the whole scale has nowhere to travel.
    /// </summary>
    private bool _CanDragTrack => DraggableTrack && Ranged && _IsInteractive && UpperValue > LowerValue;

    /// <summary>
    /// Whether a thumb carries the other one along when it runs into it. Pushing needs something to push
    /// against, so it is only ever on where the two thumbs are kept apart or merely kept in order.
    /// </summary>
    private bool _CanPush => Pushable && (NoSwap || _MinRange > 0);

    /// <summary>
    /// The lowest value the lower input is allowed to reach. The constraints are pushed into the native
    /// min/max of the inputs rather than corrected afterwards, so the browser itself never produces a value
    /// the slider would have to reject - and the thumb can never drift away from the value it draws.
    /// </summary>
    private double _LowerInputMin => _MaxRange.HasValue ? Denoise(Math.Max(_Min, UpperValue - _MaxRange.Value)) : _Min;

    /// <summary>
    /// The highest value the lower input is allowed to reach: the upper thumb, less whatever distance has to
    /// be kept from it - or, when that thumb is pushed along instead of stood against, the far end of the
    /// scale less the room the pushed thumb needs there.
    /// </summary>
    private double _LowerInputMax => _CanPush
        ? Denoise(Math.Max(_Min, _Max - _MinRange))
        : (_IsConstrained ? Denoise(Math.Max(_Min, UpperValue - _MinRange)) : _Max);

    private double _UpperInputMin => _CanPush
        ? Denoise(Math.Min(_Max, _Min + _MinRange))
        : (_IsConstrained ? Denoise(Math.Min(_Max, LowerValue + _MinRange)) : _Min);

    private double _UpperInputMax => _MaxRange.HasValue ? Denoise(Math.Min(_Max, LowerValue + _MaxRange.Value)) : _Max;

    /// <summary>
    /// The distance the two ends of the range currently keep between them, which is the width the draggable
    /// band travels with.
    /// </summary>
    private double _RangeWidth => Denoise(UpperValue - LowerValue);

    /// <summary>
    /// The highest value the draggable band can carry: its value is the lower end of the range, and the
    /// highest lower end there is room for is the one that puts the upper end at the end of the scale.
    /// </summary>
    private double _TrackInputMax => Denoise(_Max - _RangeWidth);

    /// <summary>
    /// The lower end of the filled part of the track, as a percentage of the whole scale.
    /// </summary>
    private double _FillStart => Ranged ? GetPercent(LowerValue) : GetPercent(Math.Min(_Origin, CurrentValue));

    /// <summary>
    /// The upper end of the filled part of the track, as a percentage of the whole scale.
    /// </summary>
    private double _FillEnd => Ranged ? GetPercent(UpperValue) : GetPercent(Math.Max(_Origin, CurrentValue));

    /// <summary>
    /// The marks actually drawn: the explicit ones when they are given, and otherwise the ones generated at
    /// a fixed interval. The generated series is capped, since a mark per step of a fine slider is thousands
    /// of elements nobody can tell apart anyway.
    /// </summary>
    private List<BitSliderMark> _Marks => _marks ??= BuildMarks();

    private List<BitSliderMark> BuildMarks()
    {
        if (_givenMarks is not null)
        {
            var given = _givenMarks.Where(m => m.Mark is not null && m.Value >= _Min && m.Value <= _Max).Select(m => m.Mark!);

            // A mark asked to be labelled and given no label of its own is labelled with its value, the same
            // way a generated one is - otherwise ShowMarkLabels would be a parameter that quietly does
            // nothing as soon as the marks are written out by hand. A copy is labelled rather than the mark
            // itself, since the list belongs to the caller and may well be a static one shared by several
            // sliders formatting their values differently.
            if (ShowMarkLabels is false) return given.ToList();

            return given.Select(m => m.Label.HasValue()
                                     ? m
                                     : new BitSliderMark(m.Value, GetDisplayValue(m.Value)) { Class = m.Class, Style = m.Style })
                        .ToList();
        }

        // Asking for the marks is not the only way of asking for them: a request to label them and a template to
        // label them with have no other purpose, and a parameter whose only effect is nothing at all is a
        // parameter that reads as broken. An interval is not one of them - it only spaces the marks, and a
        // MarkStep set beside RestrictToMarks before it drew anything has to keep the slider stepping freely.
        if (ShowMarks is false && ShowMarkLabels is false && MarkLabelTemplate is null) return [];

        return GenerateMarks();
    }

    private List<double> _MarkValues => _markValues ??= _Marks.Select(m => m.Value).Distinct().OrderBy(v => v).ToList();

    // What places each mark of _Marks, and its label, on the track: the point and the mark's own style, written as the
    // markup wrote them, so the style a Styles part adds is appended without building the rest again.
    private string[] _MarkStyles => _markStyles ??= [.. _Marks.Select(m => $"{GetPointStyle(GetPercent(m.Value))};{m.Style};")];

    // Takes the marks handed in, and tells whether they differ from the ones taken last time.
    private bool TakeGivenMarks()
    {
        if (Marks is null)
        {
            var had = _givenMarks is not null;
            _givenMarks = null;
            return had;
        }

        var taken = _takenMarks ?? [];
        taken.Clear();

        foreach (var mark in Marks)
        {
            taken.Add(mark is null ? default : new(mark, mark.Value, mark.Label, mark.Class, mark.Style));
        }

        if (_givenMarks is not null && CollectionsMarshal.AsSpan(taken).SequenceEqual(CollectionsMarshal.AsSpan(_givenMarks)))
        {
            _takenMarks = taken;
            return false;
        }

        _takenMarks = _givenMarks;
        _givenMarks = taken;
        return true;
    }

    private readonly record struct ScaleKey(double Min, double Max, double Step, double? MarkStep, bool ShowMarks,
                                            bool ShowMarkLabels, bool HasMarkLabelTemplate, bool Vertical,
                                            Func<double, string>? GetValueText, string? ValueFormat, CultureInfo Culture);

    private readonly record struct MarkSnapshot(BitSliderMark? Mark, double Value, string? Label, string? Class, string? Style);

    private const int MaxGeneratedMarks = 200;

    private List<BitSliderMark> GenerateMarks()
    {
        var step = MarkStep is > 0 ? MarkStep.Value : _Step;
        var range = _Range;

        if (range <= 0) return [new BitSliderMark(_Min, ShowMarkLabels ? GetDisplayValue(_Min) : null)];

        // Counted in double first: a step small enough against the range would overflow an int on the way in,
        // and an overflowed count silently produces a single mark rather than the capped series below.
        var wanted = Math.Floor(range / step);

        // A step that would draw more marks than anyone can see is widened until the series fits, which
        // keeps a "show the marks" on a thousand-step slider from putting a thousand elements in the DOM.
        var count = MaxGeneratedMarks;

        if (wanted < MaxGeneratedMarks)
        {
            count = (int)wanted;
        }
        else
        {
            step = range / MaxGeneratedMarks;
        }

        var marks = new List<BitSliderMark>(count + 2);

        for (var i = 0; i <= count; i++)
        {
            // Rounded because repeated addition of a step is where binary floating point starts showing: a
            // series of tenths would otherwise reach 0.30000000000000004 and label itself with all of it.
            var value = Denoise(_Min + i * step);

            if (value > _Max) break;

            marks.Add(new BitSliderMark(value, ShowMarkLabels ? GetDisplayValue(value) : null));
        }

        // The far end is worth a mark of its own even when the step does not land on it exactly, since it is
        // the one position of the track a reader is most likely to look for.
        if (marks.Count == 0 || marks[^1].Value < _Max)
        {
            marks.Add(new BitSliderMark(_Max, ShowMarkLabels ? GetDisplayValue(_Max) : null));
        }

        return marks;
    }

    /// <summary>
    /// Rounds off the noise binary floating point leaves behind whenever a step or a distance is added to a
    /// value: 0.1 + 0.2 reaches 0.30000000000000004, and a value carrying all of that is what would then be
    /// drawn, announced, posted and handed to the browser as a min or a max. Ten decimals is far beyond any
    /// scale a slider is asked to carry and well short of where a double runs out of precision of its own.
    /// </summary>
    private static double Denoise(double value) => double.IsFinite(value) ? Math.Round(value, 10) : value;

    /// <summary>
    /// Where a value sits along the track, from 0 to 100. An empty scale collapses everything onto its start
    /// rather than dividing by zero, and so does one that is not a scale at all.
    /// </summary>
    private double GetPercent(double value)
    {
        var range = _Range;

        if (double.IsFinite(range) is false || range <= 0) return 0;

        var fraction = (value - _Min) / range;

        if (double.IsNaN(fraction)) return 0;

        return Math.Round(Math.Clamp(fraction, 0, 1) * 100, 4);
    }

    private double ClampValue(double value)
    {
        if (double.IsNaN(value)) return _Min;

        return Math.Clamp(value, _Min, _Max);
    }

    /// <summary>
    /// Brings a pair of range ends inside the distance constraints, widening a pair that sits closer
    /// together than <see cref="MinRange"/> and narrowing one that sits further apart than
    /// <see cref="MaxRange"/>.
    /// </summary>
    /// <remarks>
    /// The constraints are otherwise handed to the inputs as their own min and max, which only works while
    /// the current values already satisfy them: a pair closer together than MinRange would hand an input a
    /// max below its own value, and the browser would quietly clamp it somewhere the component is not
    /// drawing. So every pair passes through here before anything is rendered from it.
    /// </remarks>
    private (double Lower, double Upper) NormalizeRange(double lower, double upper)
    {
        var minRange = _MinRange;

        if (minRange > 0 && upper - lower < minRange)
        {
            // The far end is preferred, and the near one moved only when there is no room left above.
            upper = Denoise(Math.Min(_Max, lower + minRange));
            lower = Denoise(Math.Max(_Min, upper - minRange));
        }

        var maxRange = _MaxRange;

        if (maxRange.HasValue && upper - lower > maxRange.Value)
        {
            upper = Denoise(lower + maxRange.Value);
        }

        return (lower, upper);
    }

    /// <summary>
    /// The text of every label the slider draws. It is the display side of the value, so it follows the
    /// culture of the user rather than the invariant one the inputs are written in.
    /// </summary>
    private string GetDisplayValue(double value)
    {
        if (GetValueText is not null) return GetValueText(value);

        return ValueFormat.HasValue()
            ? value.ToString(ValueFormat, CultureInfo.CurrentCulture)
            : value.ToString(CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// The number of values a label is measured over before the scale is taken to be too fine to walk.
    /// </summary>
    private const int MaxMeasuredValues = 100;

    /// <summary>
    /// The room the value labels hold open, in characters. Reserving the width of the longest text the scale
    /// reads keeps the track from resizing as the value moves - the `ch` unit and the tabular figures the
    /// labels are set in agree on what a digit is wide. It is a floor and not a width: a label that does turn
    /// out longer still grows past it.
    /// </summary>
    /// <remarks>
    /// The ends alone do not measure it: a fractional step reads 0.25 between the 0 and the 1 at its ends, and
    /// <see cref="GetValueText"/> promises nothing about where its longest text is - a scale reading Low,
    /// Medium, High is widest in the middle. So every value the slider can read is measured, as long as there
    /// are few enough of them to be worth walking. A scale finer than that is measured at its ends and at the
    /// values one step in from each, which is where a numeric label carries both its most digits and the
    /// decimals of the step; text of the caller's own on such a scale may still outgrow it.
    /// </remarks>
    private int _ValueChars => _valueChars ??= MeasureValueChars();

    private int MeasureValueChars()
    {
        var chars = Math.Max(CountChars(GetDisplayValue(_Min)), CountChars(GetDisplayValue(_Max)));

        var range = _Range;

        if (double.IsFinite(range) is false || range <= 0) return chars;

        var step = _Step;
        var count = Math.Floor(range / step);

        if (double.IsFinite(count) is false || count < 1) return chars;

        // The last value a step reaches, which falls short of Max whenever the range is not a whole number of
        // steps - and which a user can still pick, so it is measured like any other.
        var last = Denoise(_Min + count * step);

        if (count > MaxMeasuredValues)
        {
            chars = Math.Max(chars, CountChars(GetDisplayValue(Denoise(_Min + step))));
            chars = Math.Max(chars, CountChars(GetDisplayValue(last)));
            return Math.Max(chars, CountChars(GetDisplayValue(Denoise(last - step))));
        }

        for (var i = 1; i <= (int)count; i++)
        {
            chars = Math.Max(chars, CountChars(GetDisplayValue(Denoise(_Min + i * step))));
        }

        return chars;
    }

    // The characters a label takes room for: the directional mark a culture writes before a minus sign (fa-IR, ar-SA)
    // is invisible, so counting it would reserve a ch the label never fills.
    private static int CountChars(string text)
    {
        var count = 0;

        foreach (var c in text)
        {
            if (char.GetUnicodeCategory(c) is not UnicodeCategory.Format) count++;
        }

        return count;
    }

    /// <summary>
    /// The style of a value label: the room it holds open, followed by whatever the caller has styled it
    /// with - which comes last so that a width of the caller's own wins over the reserved one.
    /// </summary>
    private string GetValueLabelStyle(string? style) => FormattableString.Invariant($"--bit-sld-vlb-min:{_ValueChars}ch;{style}");

    private string GetAriaValueText(double value) => AriaValueText is not null ? AriaValueText(value) : GetDisplayValue(value);

    private static string ToInvariant(double value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The inline position of something that sits at a point along the track. A vertical slider grows from
    /// its bottom edge upwards, so "more" is up the same way the ArrowUp key already means more.
    /// </summary>
    private string GetPointStyle(double percent)
    {
        return Vertical
            ? FormattableString.Invariant($"bottom:{percent}%")
            : FormattableString.Invariant($"inset-inline-start:{percent}%");
    }

    /// <summary>
    /// The piece of the track a native input is laid over, as the pair of fractions its own min and max sit
    /// at along the scale.
    /// </summary>
    /// <remarks>
    /// A constrained input no longer runs across the whole scale - its thumb travels between the bounds the
    /// constraints gave it - so covering the whole track would map its value onto the wrong span and leave
    /// the invisible thumb well away from the drawn one. Since only the native thumb takes the pointer, that
    /// is a slider that cannot be grabbed where it is seen. Each input is therefore given exactly the span
    /// its bounds describe, which brings the two thumbs back together whatever the constraints are.
    /// <para>
    /// The two inputs of a ranged slider also carry the point their hit areas are cut at - the midpoint
    /// between the thumbs - so that every point of the rail belongs to the input whose thumb is nearest to
    /// it. It is given in the coordinates of the input's own span rather than of the whole scale, since that
    /// span is the box the cut is measured in.
    /// </para>
    /// </remarks>
    private string GetInputStyle(double inputMin, double inputMax, double? midPercent = null)
    {
        var start = GetPercent(inputMin) / 100;
        var end = Math.Max(start, GetPercent(inputMax) / 100);

        if (midPercent.HasValue is false)
        {
            return FormattableString.Invariant($"--bit-sld-inp-start:{start};--bit-sld-inp-end:{end}");
        }

        // A pinned input - a read-only one, or one the constraints have left no room in - has no span to
        // measure a cut against, and nothing to be grabbed for either way.
        var cut = end > start
            ? Math.Round(Math.Clamp((midPercent.Value / 100 - start) / (end - start), 0, 1), 4)
            : 0.5;

        return FormattableString.Invariant($"--bit-sld-inp-start:{start};--bit-sld-inp-end:{end};--bit-sld-inp-mid:{cut}");
    }

    /// <summary>
    /// The two ends of the draggable band, as fractions of the whole scale.
    /// </summary>
    /// <remarks>
    /// The band is a third range input laid over the whole box, whose own thumb is made as wide as the band
    /// itself. That is what makes it drag the way a band should: a press lands on the thumb rather than
    /// beside it, so the browser carries it along relative to the pointer instead of jumping it to where the
    /// press was - and the distance such a thumb has left to travel is, by the very arithmetic a range input
    /// already uses, exactly the room the band has left on the scale. Both come out of these two fractions,
    /// which is why they are handed to the stylesheet rather than a finished length.
    /// </remarks>
    private static string GetTrackInputStyle(double startPercent, double endPercent)
    {
        return FormattableString.Invariant($"--bit-sld-bar-start:{startPercent / 100};--bit-sld-bar-end:{endPercent / 100}");
    }

    /// <summary>
    /// The inline geometry of a filled segment of the track, laid along whichever axis the slider runs on.
    /// </summary>
    private string GetSegmentStyle(double start, double end)
    {
        var size = Math.Max(0, end - start);

        return Vertical
            ? FormattableString.Invariant($"bottom:{start}%;height:{size}%")
            : FormattableString.Invariant($"inset-inline-start:{start}%;width:{size}%");
    }

    /// <summary>
    /// A mark the fill has reached is painted in the contrasting color, so that it stays legible on top of
    /// the fill instead of disappearing into it. An inverted range fills the two outer segments rather than
    /// the span between the thumbs, so what counts as reached is inverted with it.
    /// </summary>
    private string GetMarkClass(BitSliderMark mark, double fillStart, double fillEnd)
    {
        // Nothing has been reached on a slider that draws no fill in the first place.
        if (NoFill) return "bit-sld-mrk";

        var percent = GetPercent(mark.Value);
        var isInside = percent >= fillStart && percent <= fillEnd;
        var isActive = (Inverted && Ranged) ? isInside is false : isInside;

        return isActive ? "bit-sld-mrk bit-sld-mrk-act" : "bit-sld-mrk";
    }

    /// <summary>
    /// The accessible name of a thumb: the one written for that end of a range, then the name of the slider
    /// as a whole, and finally its visible label - so a thumb is never left without a name.
    /// </summary>
    private string? GetThumbAriaLabel(string? specific) => specific.HasValue() ? specific : (AriaLabel.HasValue() ? AriaLabel : Label);

    /// <summary>
    /// The id of the element holding the <see cref="AriaDescription"/>, which is what the thumbs point at.
    /// </summary>
    private string DescriptionId => $"{_Id}-description";

    /// <summary>
    /// Everything the thumbs are described by: the description this slider renders, and whatever the caller has
    /// already pointed the inputs at through <see cref="BitInputBase{TValue}.InputHtmlAttributes"/>.
    /// </summary>
    /// <remarks>
    /// The two are joined rather than one winning, because the attribute the component writes lands after the
    /// splatted ones and would otherwise replace them - and a validation message, a hint or a unit the caller has
    /// associated with the field by hand is exactly the kind of thing that must not be silently dropped.
    /// aria-describedby takes a list of ids, so both simply appear in it. The error line joins them between the
    /// two, ahead of the description: what is wrong with the value is the more urgent thing to hear, and a label
    /// stands in for an error template, which may well be a bare icon with no text to describe the thumbs with.
    /// The forced state's label gives way to a message of the EditContext on screen, which is the text the reader
    /// can see.
    /// </remarks>
    private string? GetDescribedBy()
    {
        var supplied = InputHtmlAttributes is not null && InputHtmlAttributes.TryGetValue("aria-describedby", out var value)
            ? value?.ToString()
            : null;

        return JoinTokenLists(
            supplied,
            HasErrorAriaLabel && (HasErrorMessage || ShownValidationMessage is null) ? ErrorLabelId
                : HasErrorLine ? ErrorId
                : null,
            AriaDescription.HasValue() ? DescriptionId : null);
    }

    /// <summary>
    /// The id of the error line, which is what the thumbs point at while it is shown.
    /// </summary>
    private string ErrorId => $"{_Id}-error";

    /// <summary>
    /// The id of the visually hidden <see cref="ErrorMessageAriaLabel"/>, which stands in for the error line.
    /// </summary>
    private string ErrorLabelId => $"{_Id}-error-label";

    /// <summary>
    /// Whether the slider carries a visible error message, which is what the error line is rendered for.
    /// </summary>
    private bool HasErrorMessage => ErrorMessageTemplate is not null || ErrorMessage.HasValue();

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app
    // has no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? ShownValidationMessage => ShowValidationMessage && HasErrorMessage is false ? FieldValidationMessage : null;

    // Whether the error line under the Slider is rendered, for the app's own message or for the EditContext's.
    private bool HasErrorLine => HasErrorMessage || ShownValidationMessage is not null;

    /// <summary>
    /// Whether the app itself has rejected the value of the slider, by the flag or by a message saying why.
    /// </summary>
    /// <remarks>
    /// A message saying what is wrong with the value is a rejection of it, so it marks the slider the same way the
    /// flag does instead of leaving a red line under a track that still looks accepted.
    /// </remarks>
    protected override bool HasError => Invalid || HasErrorMessage;

    /// <summary>
    /// Whether <see cref="ErrorMessageAriaLabel"/> speaks for the rejection on screen: a template, which wins over a
    /// plain message and is free to render anything at all, or the forced state without a message.
    /// </summary>
    /// <remarks>
    /// A whitespace label is no label - announcing it would leave the slider sounding accepted.
    /// </remarks>
    private bool HasErrorAriaLabel => ErrorMessageAriaLabel.HasValue()
                                      && (ErrorMessageTemplate is not null || (Invalid && ErrorMessage.HasNoValue()));

    /// <summary>
    /// What the live region carries, which is the rejection on screen and nothing else.
    /// </summary>
    /// <remarks>
    /// It always matches what is shown: a plain message is its own text, while a template - never read out itself,
    /// since a live region reading out a block of markup is worse than one saying nothing - is announced through its
    /// label, or as "Invalid input" rather than left in silence. The forced state is the one rejection only announced
    /// with a label of its own, its reason being explained elsewhere.
    /// </remarks>
    private string? LiveText => HasErrorAriaLabel ? ErrorMessageAriaLabel
                                : ErrorMessageTemplate is not null ? BitStrings.Current.InvalidInput
                                : ErrorMessage.HasValue() ? ErrorMessage
                                : null;

    /// <summary>
    /// The element a thumb borrows its name from when there is no text to name it with directly.
    /// </summary>
    /// <remarks>
    /// A slider labelled only by a <see cref="LabelTemplate"/> has no string to put in an aria-label, and the
    /// for/id association of the label element only ever reaches one input - which leaves the upper thumb of
    /// a ranged slider nameless. Pointing both of them at the label element covers every case at once.
    /// </remarks>
    private string? GetThumbAriaLabelledBy(string? specific)
    {
        if (GetThumbAriaLabel(specific).HasValue()) return null;

        return (Label.HasValue() || LabelTemplate is not null) ? $"{_Id}-label" : null;
    }

    /// <summary>
    /// Whether the value can be changed at all.
    /// </summary>
    /// <remarks>
    /// A native range input ignores the readonly attribute entirely, so a read-only slider pins its inputs
    /// by handing each one a min and a max that are both its current value: the browser then refuses the
    /// change itself instead of the component having to undo it afterwards. The true bounds are still
    /// announced, through the explicit aria-valuemin and aria-valuemax the inputs always carry.
    /// </remarks>
    private bool _IsInteractive => Disabled is false && ReadOnly is false;



    /// <summary>
    /// Snaps a value the user has just produced onto the nearest mark.
    /// </summary>
    /// <remarks>
    /// The nearest mark alone is not enough for the keyboard: a single Step is usually shorter than the gap
    /// between two marks, so the value it lands on would snap straight back to the mark it started from and
    /// the arrow keys would do nothing at all. A key is therefore carried on to the next mark in the
    /// direction it was going whenever rounding would have undone it. A pointer is not: it lands where it is
    /// pointing, and carrying it on would send the thumb a whole mark further than the pointer ever went -
    /// and then back again on the next move, which is a drag that jitters rather than one that snaps.
    /// </remarks>
    private double SnapToMark(double value, double from, bool fromKeyboard)
    {
        if (RestrictToMarks is false) return value;

        var marks = _MarkValues;

        if (marks.Count == 0) return value;

        var nearest = marks[0];

        foreach (var mark in marks)
        {
            if (Math.Abs(mark - value) < Math.Abs(nearest - value))
            {
                nearest = mark;
            }
        }

        if (fromKeyboard is false) return nearest;

        if (nearest != from || value == from) return nearest;

        // Rounding would have cancelled the move, so it is carried on to the next mark that way instead.
        return value > from
            ? marks.FirstOrDefault(m => m > from, nearest)
            : marks.LastOrDefault(m => m < from, nearest);
    }

    /// <summary>
    /// Holds a value that snapping has just moved inside the bounds the input it belongs to actually carries.
    /// </summary>
    /// <remarks>
    /// Every other move is already held there by the browser, since the range constraints are pushed into the
    /// min and the max of the inputs - but snapping happens after the browser is done with the move, and
    /// carrying a key on to the next mark is a distance those bounds never saw. Left alone it would take a
    /// thumb straight through the one beside it, and the normalization that follows would then drag that other
    /// thumb along - a push on a slider nobody asked to be pushable. The mark nearest to it that does fit is
    /// where such a move belongs instead; a scale with no mark inside the bounds at all leaves the thumb
    /// against the bound itself, which is still the furthest it was allowed to go.
    /// </remarks>
    private double ConstrainSnapped(double value, double min, double max)
    {
        if (RestrictToMarks is false) return value;

        if (value >= min && value <= max) return value;

        double? nearest = null;

        foreach (var mark in _MarkValues)
        {
            if (mark < min || mark > max) continue;

            if (nearest is null || Math.Abs(mark - value) < Math.Abs(nearest.Value - value))
            {
                nearest = mark;
            }
        }

        return nearest ?? ClampInto(value, min, max);
    }

    /// <summary>
    /// Notes that the change about to arrive was produced by a key, and whether that key was one of the
    /// larger jumps. Only the keys that actually move a range input count, so that a key which changes
    /// nothing - a Tab out of the slider - does not leave the next drag looking like a keystroke.
    /// </summary>
    private void HandleOnKeyDown(KeyboardEventArgs e, BitSliderInput input)
    {
        // A press released off the input raises no pointerup on it, and one that moved nothing no change either; a key
        // is no part of it in any case, and what the key moves - a LargeStep jump, a snap to a mark - has to be written
        // to the input. No render is needed for that here: the input event the key raises renders the values. The
        // press of another input is no part of the key either, and is left as it is.
        ReleasePress(input);

        var isArrow = e.Key is "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown";
        var isPage = e.Key is "PageUp" or "PageDown";

        _keyboardChange = isArrow || isPage || e.Key is "Home" or "End";

        // A browser measures a Page key its own way and makes nothing at all of a Shift, so both are
        // re-measured against LargeStep - but only once there is one to measure against, since taking the
        // Page keys over to hand them the very distance the browser already chose would be no change at all.
        _largeStepChange = LargeStep is > 0 && (isPage || (isArrow && e.ShiftKey));
    }

    /// <summary>
    /// Clears what a key left behind. A key that moves nothing - an ArrowRight already at the end of the
    /// scale, a Page key on a slider the constraints have pinned - produces no input event to clear the flag
    /// on, and the drag that came next would be carried on to the following mark as if it were a keystroke.
    /// </summary>
    private void HandleOnPointerDown(PointerEventArgs e, BitSliderInput input)
    {
        _keyboardChange = false;
        _largeStepChange = false;

        // The press of another input still under way is joined; one whose values have moved by anything else since is
        // over (see GetRenderedValueAttributes), released off its input with neither a pointerup nor a change.
        _press = _press is { } press && press.Values == PressValues
            ? press with { Pressed = press.Pressed | input }
            : new(PressValues, input);
    }

    private InputHandlers CreateInputHandlers(BitSliderInput input)
        => new(EventCallback.Factory.Create<KeyboardEventArgs>(new object(), (KeyboardEventArgs e) => HandleOnKeyDown(e, input)),
               EventCallback.Factory.Create<PointerEventArgs>(new object(), (PointerEventArgs e) => HandleOnPointerDown(e, input)),
               EventCallback.Factory.Create<PointerEventArgs>(this, (PointerEventArgs _) => ReleasePress(input)));

    /// <summary>
    /// Ends the press of one input, which hands that input back the value the component holds; the other inputs keep
    /// the values their own presses hold, and the whole press is over once none of them is pressed any more.
    /// </summary>
    private void ReleasePress(BitSliderInput input)
    {
        if (_press is not { } press) return;

        var pressed = press.Pressed & ~input;

        _press = pressed == BitSliderInput.None
            ? null
            : input switch
            {
                BitSliderInput.Value => press with { Pressed = pressed, Value = null },
                BitSliderInput.Lower => press with { Pressed = pressed, Lower = null },
                BitSliderInput.Upper => press with { Pressed = pressed, Upper = null },
                _ => press with { Pressed = pressed, Track = null },
            };
    }

    /// <summary>
    /// What a press that moves the slider changes, and nothing else should while it lasts.
    /// </summary>
    private (double Value, double A, double B) PressValues => (CurrentValue, _thumbA, _thumbB);

    /// <summary>
    /// The value attributes the inputs are rendered with: the ones the component holds (see GetValueAttributes), except
    /// that an input a press is moving keeps the value its last event carried until the press is over (see _press).
    /// </summary>
    private (string? Value, string Lower, string Upper, string Track) GetRenderedValueAttributes()
    {
        var current = GetValueAttributes();

        if (_press is not { } press) return current;

        if (_handlingPressInput)
        {
            _press = press with { Values = PressValues };
        }
        else if (press.Values != PressValues)
        {
            _press = null;
            return current;
        }

        return (press.Value ?? current.Value, press.Lower ?? current.Lower, press.Upper ?? current.Upper, press.Track ?? current.Track);
    }

    /// <summary>
    /// Takes the value an input event carried, and marks the event as a move of the press under way - if there is one -
    /// until the returned scope is disposed: the values it moves the slider to, in the renders it causes and once it is
    /// done, are the press's own and keep the hold rather than end it. Only a pressed input holds the value its event
    /// carried: one a key moves while another is pressed is written what the component makes of the move.
    /// </summary>
    private PressInputScope BeginInput(BitSliderInput input, string? value)
    {
        if (_press is { } press)
        {
            if (press.Pressed.HasFlag(input))
            {
                _press = input switch
                {
                    BitSliderInput.Value => press with { Value = value },
                    BitSliderInput.Lower => press with { Lower = value },
                    BitSliderInput.Upper => press with { Upper = value },
                    _ => press with { Track = value },
                };
            }

            _handlingPressInput = true;
        }

        return new(this);
    }

    private readonly struct PressInputScope(BitSlider slider) : IDisposable
    {
        public void Dispose()
        {
            slider._handlingPressInput = false;

            if (slider._press is { } press)
            {
                slider._press = press with { Values = slider.PressValues };
            }
        }
    }

    private readonly record struct InputHandlers(EventCallback<KeyboardEventArgs> KeyDown,
                                                 EventCallback<PointerEventArgs> PointerDown,
                                                 EventCallback<PointerEventArgs> PointerEnd);

    /// <summary>
    /// A press of the inputs: the values it last left the slider on, the inputs still pressed, and the value the last
    /// event of each pressed input it moved carried (null for one it has not moved).
    /// </summary>
    private readonly record struct SliderPress((double Value, double A, double B) Values,
                                               BitSliderInput Pressed,
                                               string? Value = null,
                                               string? Lower = null,
                                               string? Upper = null,
                                               string? Track = null);

    /// <summary>
    /// The value attributes of the inputs: the value the component holds, except for the single pass
    /// ResyncInputAsync spends on the one the browser is holding - see there for why that pass exists.
    /// </summary>
    private (string? Value, string Lower, string Upper, string Track) GetValueAttributes()
        => (_rawValue.HasValue ? ToInvariant(_rawValue.Value) : CurrentValueAsString,
            ToInvariant(_rawA ?? _thumbA),
            ToInvariant(_rawB ?? _thumbB),
            ToInvariant(_rawBar ?? LowerValue));

    /// <summary>
    /// The value a change actually lands on: the one the browser produced, except for the larger keyboard
    /// jumps, which are taken the same way but <see cref="LargeStep"/> at a time.
    /// </summary>
    /// <remarks>
    /// The direction is read off the move the browser has already made rather than off the key that caused
    /// it, since a horizontal RTL slider maps the arrows onto the scale the other way round - and a key that
    /// moved nothing has no direction to be taken further in.
    /// </remarks>
    private double ResolveIncoming(double parsed, double from, bool largeStep)
    {
        if (largeStep is false || parsed == from) return parsed;

        return ClampValue(Denoise(parsed > from ? from + _LargeStep : from - _LargeStep));
    }

    /// <summary>
    /// Holds a value inside a pair of bounds that are not guaranteed to be in order, which is what a pair of
    /// range constraints that contradict each other can leave behind.
    /// </summary>
    private static double ClampInto(double value, double min, double max) => max < min ? min : Math.Clamp(value, min, max);

    private async Task HandleOnInput(string? value)
    {
        using var press = BeginInput(BitSliderInput.Value, value);

        // Read and cleared before the change is refused as well as before it is taken, so that a slider which
        // is turned interactive again does not begin with a keystroke somebody made while it was not.
        var fromKeyboard = _keyboardChange;
        var largeStep = _largeStepChange;
        _keyboardChange = false;
        _largeStepChange = false;

        if (_IsInteractive is false) return;

        if (RestrictToMarks is false && largeStep is false)
        {
            await SetCurrentValueAsStringAsync(value);
            return;
        }

        if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) is false) return;

        var incoming = ResolveIncoming(parsed, CurrentValue, largeStep);

        var snapped = ClampValue(SnapToMark(incoming, CurrentValue, fromKeyboard));

        if (snapped == CurrentValue) return;

        await SetCurrentValueAsync(snapped);
    }

    private async Task HandleOnChange(ChangeEventArgs e)
    {
        // The change that ends a drag ends its press as well, released off the input or not.
        ReleasePress(BitSliderInput.Value);

        if (_IsInteractive is false) return;

        await OnChangeEnd.InvokeAsync(CurrentValue);

        await ResyncInputAsync(e.Value?.ToString(), CurrentValue, v => _rawValue = v);
    }

    private async Task HandleOnRangeInput(string? value, bool isLower)
    {
        using var press = BeginInput(isLower ? BitSliderInput.Lower : BitSliderInput.Upper, value);

        var fromKeyboard = _keyboardChange;
        var largeStep = _largeStepChange;
        _keyboardChange = false;
        _largeStepChange = false;

        if (_IsInteractive is false) return;
        if (InvalidRangeBinding()) return;

        if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) is false) return;

        parsed = ResolveIncoming(parsed, isLower ? _thumbA : _thumbB, largeStep);

        if (largeStep)
        {
            // A jump measured here is not one the browser held inside the bounds of the input, so the
            // constraints that were pushed into those bounds are applied to it directly instead.
            parsed = isLower
                ? ClampInto(parsed, _LowerInputMin, _LowerInputMax)
                : ClampInto(parsed, _UpperInputMin, _UpperInputMax);
        }

        double lower;
        double upper;

        if (_CanPush)
        {
            // Pushing and crossing are opposites, so the two inputs keep their sides and the one that moved
            // simply carries the other along as soon as it runs into it. The far end of the scale is where
            // the pushed thumb stops, and the pushing one then comes to rest beside it rather than through it.
            if (isLower)
            {
                _thumbA = ClampValue(SnapToMark(parsed, _thumbA, fromKeyboard));

                if (_thumbB - _thumbA < _MinRange) _thumbB = Denoise(Math.Min(_Max, _thumbA + _MinRange));
                if (_thumbB - _thumbA < _MinRange) _thumbA = Denoise(Math.Max(_Min, _thumbB - _MinRange));
            }
            else
            {
                _thumbB = ClampValue(SnapToMark(parsed, _thumbB, fromKeyboard));

                if (_thumbB - _thumbA < _MinRange) _thumbA = Denoise(Math.Max(_Min, _thumbB - _MinRange));
                if (_thumbB - _thumbA < _MinRange) _thumbB = Denoise(Math.Min(_Max, _thumbA + _MinRange));
            }

            (lower, upper) = NormalizeRange(_thumbA, _thumbB);
            (_thumbA, _thumbB) = (lower, upper);

            await SetRangeAsync(lower, upper);
            return;
        }

        // Snapping is held against the bounds the constraints gave the moving input, which the browser has
        // already applied to the move itself but which the snap that follows it would otherwise step over.
        if (isLower)
        {
            _thumbA = ConstrainSnapped(SnapToMark(parsed, _thumbA, fromKeyboard), _LowerInputMin, _LowerInputMax);
        }
        else
        {
            _thumbB = ConstrainSnapped(SnapToMark(parsed, _thumbB, fromKeyboard), _UpperInputMin, _UpperInputMax);
        }

        // The inputs are never re-sorted, so the ends of the range are read off them instead: whichever one
        // the pointer has taken further is the upper end, which is what lets the thumbs cross. The browser
        // already holds each input inside the bounds the constraints give it, so the normalization here only
        // has anything left to do when snapping to the marks has moved a thumb past one of them.
        (lower, upper) = NormalizeRange(Math.Min(_thumbA, _thumbB), Math.Max(_thumbA, _thumbB));

        // What came out of the normalization goes back into the inputs, keeping whichever of them currently
        // holds the upper end so a crossed pair stays crossed. Without this the render that follows would put
        // the un-normalized value back on an input while the thumb beside it is drawn at the normalized one -
        // and a re-render of an unbound slider never passes through OnParametersSet to correct it.
        if (_thumbA > _thumbB)
        {
            (_thumbA, _thumbB) = (upper, lower);
        }
        else
        {
            (_thumbA, _thumbB) = (lower, upper);
        }

        await SetRangeAsync(lower, upper);
    }

    private async Task HandleOnRangeChange(ChangeEventArgs e, bool isLower)
    {
        ReleasePress(isLower ? BitSliderInput.Lower : BitSliderInput.Upper);

        if (_IsInteractive is false) return;

        await OnRangeChangeEnd.InvokeAsync(new BitSliderRangeValue(LowerValue, UpperValue));

        await (isLower
            ? ResyncInputAsync(e.Value?.ToString(), _thumbA, v => _rawA = v)
            : ResyncInputAsync(e.Value?.ToString(), _thumbB, v => _rawB = v));
    }

    /// <summary>
    /// Moves the whole range as the band between the thumbs is dragged. The band keeps the width it had, so
    /// the value the input carries - the lower end - is all there is to read, and every distance constraint
    /// is satisfied throughout by construction.
    /// </summary>
    private async Task HandleOnTrackInput(string? value)
    {
        using var press = BeginInput(BitSliderInput.Track, value);

        if (_IsInteractive is false) return;
        if (InvalidRangeBinding()) return;

        if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) is false) return;

        var width = _RangeWidth;

        // Snapping the leading end alone is what a band on a marked scale can promise: the trailing one is
        // held a fixed distance away, which an irregular scale has no reason to have a mark at. The band
        // stops when its far end reaches the end of the scale rather than being squashed against it, and a
        // snap that would take it past that lands on the outermost mark still leaving room for the width.
        var lower = ConstrainSnapped(SnapToMark(parsed, LowerValue, false), _Min, _TrackInputMax);

        lower = ClampInto(lower, _Min, _TrackInputMax);

        var upper = ClampValue(Denoise(lower + width));

        _thumbA = lower;
        _thumbB = upper;

        await SetRangeAsync(lower, upper);
    }

    private async Task HandleOnTrackChange(ChangeEventArgs e)
    {
        ReleasePress(BitSliderInput.Track);

        if (_IsInteractive is false) return;

        await OnRangeChangeEnd.InvokeAsync(new BitSliderRangeValue(LowerValue, UpperValue));

        await ResyncInputAsync(e.Value?.ToString(), LowerValue, v => _rawBar = v);

        await ReleaseBandFocusAsync();
    }

    /// <summary>
    /// Notes that the band is being pressed, and clears what a key left behind the way every other press does.
    /// </summary>
    private void HandleOnTrackPointerDown(PointerEventArgs e)
    {
        HandleOnPointerDown(e, BitSliderInput.Track);

        _bandPressed = true;
    }

    /// <summary>
    /// The end of a band drag. The change event is the other end of the same gesture, so whichever of the two
    /// arrives first hands the focus back and the other finds nothing left to do; a press that moved the band
    /// nowhere fires no change at all, which is why the pointer is listened to as well.
    /// </summary>
    /// <remarks>
    /// A pointercancel ends the gesture too, and with neither a pointerup nor a change behind it: a touch on the
    /// band that turns into a scroll of the page is taken over by the browser part way through. Without it the
    /// focus would be left resting on the hidden band, and the press flag set for a press long since over.
    /// </remarks>
    private Task HandleOnTrackPointerEndAsync(PointerEventArgs e)
    {
        ReleasePress(BitSliderInput.Track);

        return ReleaseBandFocusAsync();
    }

    /// <summary>
    /// Hands the focus a band press took back to the lower thumb.
    /// </summary>
    /// <remarks>
    /// The band is not a tab stop and is outside the accessibility tree, since it selects nothing the two
    /// thumbs do not already carry. That makes it the wrong place for the focus to come to rest: every arrow
    /// key would move the whole range with nothing announcing it, and a screen reader would find itself on an
    /// element it cannot see. The lower thumb is where a keyboard picks the range up instead - the first of
    /// its two tab stops, and the end the band's own value stands for.
    /// </remarks>
    private async Task ReleaseBandFocusAsync()
    {
        if (_bandPressed is false) return;

        _bandPressed = false;

        if (IsDisposed) return;

        // The thumb is already on the screen - the pointer was just on it - so there is nothing to scroll to,
        // and scrolling to it would move the page out from under the gesture that has only now finished.
        await _lowerInputRef.FocusSafelyAsync(true);
    }

    /// <summary>
    /// Puts the value the component holds back onto the native input whenever the browser has been left
    /// holding a different one - a change that was snapped to a mark, refused by a one-way binding, or
    /// rounded onto the step grid on the way in.
    /// </summary>
    /// <remarks>
    /// Blazor writes an attribute to the element only when it differs from the one the previous render put
    /// there, and the one the previous render put there is exactly the value the input has since drifted away
    /// from - so simply rendering again changes nothing, and the invisible thumb stays where the browser left
    /// it while the drawn one stands somewhere else. The input is therefore taken through the value the
    /// browser is holding first, which turns the render after it into a change the diff will carry all the
    /// way to the DOM. Nothing is drawn from the intermediate value: it lives for one pass and is gone.
    /// </remarks>
    private async Task ResyncInputAsync(string? raw, double held, Action<double?> hold)
    {
        if (double.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) is false) return;

        if (parsed == held) return;

        hold(parsed);
        StateHasChanged();

        // Yielding is what separates the two passes: without it both assignments would land in the same
        // render and the element would never be written to.
        await Task.Yield();

        // A slider taken off the page between the two passes - the release of a pointer that closed the panel
        // it sits in - has no second render to give, and asking a disposed component for one throws.
        if (IsDisposed) return;

        hold(null);
        StateHasChanged();
    }

    private async Task HandleOnFocusIn(FocusEventArgs e)
    {
        if (Disabled) return;

        await OnFocusIn.InvokeAsync(e);
    }

    private async Task HandleOnFocusOut(FocusEventArgs e)
    {
        if (Disabled) return;

        await OnFocusOut.InvokeAsync(e);
    }

    /// <summary>
    /// Reports a pair of range ends to everything bound to them, without the OnRangeChange that stands for a
    /// change the user made: this is the slider correcting what it was handed, not the user moving a thumb.
    /// </summary>
    private async Task NotifyRangeAsync(double lower, double upper)
    {
        await LowerValueChanged.InvokeAsync(lower);
        await UpperValueChanged.InvokeAsync(upper);
        await RangeValueChanged.InvokeAsync(new BitSliderRangeValue(lower, upper));

        // A correction moves the field as surely as a drag does, so the EditContext is told about it here as
        // well - otherwise a pair narrowed to fit the constraints would keep the error of the pair it replaced.
        NotifyFieldChanged();
    }

    private async Task SetRangeAsync(double lower, double upper)
    {
        var lowerChanged = LowerValue != lower;
        var upperChanged = UpperValue != upper;

        if (lowerChanged is false && upperChanged is false) return;

        LowerValue = lower;
        UpperValue = upper;

        if (lowerChanged)
        {
            await LowerValueChanged.InvokeAsync(lower);
        }

        if (upperChanged)
        {
            await UpperValueChanged.InvokeAsync(upper);
        }

        var range = new BitSliderRangeValue(lower, upper);

        // The composite parameter is notified whichever end moved, since either one is a change of the range.
        await RangeValueChanged.InvokeAsync(range);

        NotifyFieldChanged();

        await OnRangeChange.InvokeAsync(range);
    }

    /// <summary>
    /// Whether the range is pinned by a binding that has no way of being told about a change. Each of the
    /// three parameters that can carry the range blocks on its own: one bound one-way, with neither its
    /// Changed callback nor OnRangeChange to report to, is a value the parent means to control.
    /// </summary>
    private bool InvalidRangeBinding()
    {
        if (OnRangeChange.HasDelegate) return false;

        if (LowerValueHasBeenSet && LowerValueChanged.HasDelegate is false) return true;
        if (UpperValueHasBeenSet && UpperValueChanged.HasDelegate is false) return true;
        if (RangeValueHasBeenSet && RangeValueChanged.HasDelegate is false) return true;

        return false;
    }
}
