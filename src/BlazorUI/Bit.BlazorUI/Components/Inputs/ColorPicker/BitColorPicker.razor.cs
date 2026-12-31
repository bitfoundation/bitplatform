using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// The color picker (ColorPicker) is used to browse through and select colors. It lets people navigate a
/// saturation-brightness area and a hue slider, dial the transparency in with an alpha slider, type the
/// color into hexadecimal or Red-Green-Blue (RGB) text fields, pick it from a row of presets, or sample it
/// from anywhere on the screen with the browser's eyedropper.
/// </summary>
/// <remarks>
/// <para>
/// The value is read and written in whichever CSS notation it arrives in - hexadecimal, <c>rgb()</c>,
/// <c>hsl()</c>, a named color - unless a <see cref="Format"/> pins it to one, and the whole picker is
/// operable from the keyboard. Hexadecimal in three, four, six or eight digits, <c>rgb()</c> and <c>rgba()</c>,
/// <c>hsl()</c> and <c>hsla()</c>, <c>hwb()</c>, <c>lab()</c> and <c>lch()</c>, <c>oklab()</c> and <c>oklch()</c>,
/// <c>color(srgb ...)</c>, a CSS color keyword such as "tomato", and <c>transparent</c> are all understood, in both
/// the comma-separated and the modern space-separated syntax - as are <c>hsv()</c> and <c>hsva()</c>, which are not
/// CSS notations but the model the picker itself is built on. A null or unrecognized value shows white and is left
/// as it is, so a required picker bound to nothing stays invalid until a color is actually picked.
/// </para>
/// <para>
/// It takes part in an EditForm like every other input: the value is validated through the cascading EditContext,
/// and the base <see cref="BitInputBase{TValue}.OnChange"/> reports the new value whenever it moves, a step of a drag
/// included, beside the <see cref="OnColorChange"/> and <see cref="OnChangeEnd"/> that carry the color in every
/// notation.
/// </para>
/// <para>
/// A read-only picker still shows its color at full contrast, but nothing about it can be changed. Every control
/// stays in the tab order and keeps its colors, since a read-only picker exists to be read: the widgets that hold a
/// value declare <c>aria-readonly</c> or the native <c>readonly</c>, and the buttons that would change the color
/// declare <c>aria-disabled</c>. Only a disabled picker leaves the interaction altogether.
/// </para>
/// </remarks>
public partial class BitColorPicker : BitInputBase<string?>
{
    private bool _dragged;
    // Whether the picker is part-way through publishing a color it has just moved to, in which case the
    // parameters arriving at it are its own half-applied output rather than anything a consumer chose.
    // A binding callback is not a place the picker gets to finish its work in: a consumer re-renders from
    // inside it - which is what @bind does - so the picker is back in OnParametersSet before the callback it
    // is awaiting has even returned, holding the string it has just written and, for one line longer, a
    // stale record of having written it. Read as a color pushed in from outside, that string is parsed
    // again, and parsing a hexadecimal or rgb() notation re-derives the hue from its eight-bit channels -
    // coarse enough at low saturation to move the hue a degree or two on every frame of a drag, which walks
    // the hue slider out from under the pointer and repaints the whole gradient with it. Nothing the picker
    // publishes is worth re-reading, so while it is publishing, none of it is.
    private bool _publishing;
    private bool _initialized;
    private double _alphaParam = 1;
    private string? _colorParam;
    private string? _abortControllerId;
    private bool _eyeDropperChecked;
    private bool _eyeDropperSupported;
    // Whether the drag listeners are attached to a gradient that is still on the page. The gradient is
    // optional, and Blazor removes the element when it goes, which takes the listeners with it.
    private bool _pointerRegistered;
    private BitColorFormat? _formatEmitted;
    private BitColorFormat? _formatParam;
    private bool _formatParamRead;
    // Whether the live region that announces an error message is rendered (see OnParametersSet).
    private bool _hasLiveRegion;
    private string? _contrastParam;
    private BitInternalColor? _contrastColor;
    private readonly BitInternalColor _color = new();
    private static readonly BitColorPickerStrings _defaultStrings = new();
    private BitColorFormat _format = BitColorFormat.Rgb;
    private ElementReference _saturationPickerRef;
    private ElementReference _hexInputRef;
    private ElementReference _hueInputRef;
    private ElementReference _alphaSliderRef;
    private ElementReference _alphaInputRef;
    private ElementReference _eyeDropperRef;
    private ElementReference _inputsModeSwitchRef;
    private readonly ElementReference[] _channelInputRefs = new ElementReference[3];
    private DotNetObjectReference<BitColorPicker>? _dotnetObj;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the color picker component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple color picker components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitColorPickerParams.ParamName)]
    public BitColorPickerParams? CascadingParameters { get; set; }



    /// <summary>
    /// Indicates the Alpha value, from 0 (fully transparent) to 1 (fully opaque).
    /// </summary>
    /// <remarks>
    /// The alpha is tracked whether or not <see cref="ShowAlphaSlider"/> renders a control for it, and a
    /// color string that carries its own alpha - an <c>rgba()</c>, an <c>hsla()</c> or an eight-digit hex -
    /// overrides this parameter, since it is the more specific answer of the two.
    /// </remarks>
    [Parameter, TwoWayBound] public double Alpha { get; set; } = 1;

    /// <summary>
    /// Whether the picker takes the focus on the first render, landing on the saturation-brightness area - or,
    /// on a picker built without it, on whichever of its controls comes first.
    /// </summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitColorPicker.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitColorPickerClassStyles? Classes { get; set; }

    /// <summary>
    /// The color the contrast readout measures the picked color against - the background it is going to be
    /// read on. It accepts any of the notations the <see cref="BitInputBase{TValue}.Value"/> does, and defaults to white.
    /// </summary>
    /// <remarks>
    /// A semi-transparent picked color is composited onto this one before the ratio is taken, since that is
    /// what the eye will actually see. Only rendered where <see cref="ShowContrast"/> asks for it.
    /// </remarks>
    [Parameter] public string? ContrastColor { get; set; }

    /// <summary>
    /// The set of channels the text fields start in, for a picker whose <see cref="InputsMode"/> is not
    /// bound. It is read once, while the picker initializes, so the inputs mode switch - and anything else
    /// that moves the mode afterwards - keeps what it moved to.
    /// </summary>
    [Parameter] public BitColorInputsMode? DefaultInputsMode { get; set; }

    /// <summary>
    /// A line at the foot of the picker saying why its color was rejected, which marks the picker invalid in the
    /// same way <see cref="Invalid"/> does and is announced the moment it shows up rather than only on the next focus.
    /// </summary>
    /// <remarks>
    /// It is meant for a rejection the app itself knows about - a server that refused the color, a rule spanning two
    /// fields. A picker inside an <c>EditForm</c> already gets its messages from the cascading EditContext, which
    /// <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it is set - or
    /// the <c>ValidationMessage</c> component shows wherever the page puts it. The picker holds one color, so it has
    /// one message, which every control that holds the color - the gradient, the sliders and the text fields - is
    /// described by.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the picker the moment the rejection
    /// shows up - in place of the default "Invalid input" for a template, and only when it is set for the forced
    /// state, whose reason is usually explained (and announced) elsewhere - and every control that holds the color
    /// references it through its aria-describedby attribute, so the same reason is read out on every later focus too.
    /// A plain <see cref="ErrorMessage"/> is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a template
    /// switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// Custom content of the error message, replacing the plain <see cref="ErrorMessage"/> text and marking the
    /// picker invalid in the same way.
    /// </summary>
    /// <remarks>
    /// It replaces the message for a screen reader as well: a template is free to render anything at all, so the
    /// live region announces <see cref="ErrorMessageAriaLabel"/> for it, or a bare "Invalid input" when that is not
    /// set - never the plain <see cref="ErrorMessage"/> it hides.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Gets or sets the icon of the eye dropper button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="EyeDropperIconName"/> when both are set.
    /// </summary>
    /// <example>
    /// Bootstrap: EyeDropperIcon="BitIconInfo.Bi("eyedropper")"
    /// FontAwesome: EyeDropperIcon="BitIconInfo.Fa("solid eye-dropper")"
    /// Custom CSS: EyeDropperIcon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? EyeDropperIcon { get; set; }

    /// <summary>
    /// Custom icon name for the eye dropper button. If unset, default will be the Eyedropper icon.
    /// The icon name should be from the Fluent UI icon set. For external icon libraries, use <see cref="EyeDropperIcon"/> instead.
    /// </summary>
    [Parameter] public string? EyeDropperIconName { get; set; }

    /// <summary>
    /// The CSS notation the color value is written in. When left unset the picker answers in the same
    /// notation the <see cref="BitInputBase{TValue}.Value"/> arrived in, so a hexadecimal binding stays hexadecimal and an
    /// <c>rgb()</c> one stays <c>rgb()</c>.
    /// </summary>
    [Parameter] public BitColorFormat? Format { get; set; }

    /// <summary>
    /// Which channels the text fields are written in: the hexadecimal field with the Red-Green-Blue
    /// channels beside it, either of those on its own, or the hue-saturation-lightness and
    /// hue-saturation-brightness triplets.
    /// </summary>
    /// <remarks>
    /// This is how the color is typed, not how it is published - a picker edited in HSL still answers in
    /// whatever <see cref="Format"/> says. It only takes effect where <see cref="ShowInputs"/> renders the
    /// fields at all, and <see cref="ShowInputsModeSwitch"/> lets the user move it themselves - which is
    /// why a mode that is only a starting point belongs in <see cref="DefaultInputsMode"/>, set one way and
    /// left alone, rather than in an unbound value of this one, which every re-render would put back.
    /// </remarks>
    [Parameter, TwoWayBound] public BitColorInputsMode InputsMode { get; set; }

    /// <summary>
    /// Gets or sets the icon of the inputs mode switch button using custom CSS classes for external icon
    /// libraries. Takes precedence over <see cref="InputsModeSwitchIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? InputsModeSwitchIcon { get; set; }

    /// <summary>
    /// Custom icon name for the inputs mode switch button. If unset, default will be the Sort icon.
    /// The icon name should be from the Fluent UI icon set. For external icon libraries, use
    /// <see cref="InputsModeSwitchIcon"/> instead.
    /// </summary>
    [Parameter] public string? InputsModeSwitchIconName { get; set; }

    /// <summary>
    /// Marks the color of the picker as invalid, giving a color rejected by something other than the cascading
    /// EditContext - a server, a rule of the app, a validator of its own - the same look and the same
    /// <c>aria-invalid</c> attribute, on every control that holds the color, that a failing data annotation gives it.
    /// </summary>
    /// <remarks>
    /// A picker failing its own validation stays invalid regardless of this parameter. Pair it with
    /// <see cref="ErrorMessage"/> to say what is wrong; a message on its own already implies this state. On its own
    /// it says nothing more to a screen reader unless <see cref="ErrorMessageAriaLabel"/> gives it a reason to
    /// announce.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// The text that names the picker. It is not a <c>label</c> element: with no single input to point a
    /// <c>for</c> at, one would label nothing, so the panel is named through <c>aria-labelledby</c> instead.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// Custom markup in place of the plain <see cref="Label"/> text, for when the name needs more than a
    /// string - an icon beside it, a required marker, a link.
    /// </summary>
    [Parameter] public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// Callback for when the user finishes changing the value: the drag ends, the slider is released, a
    /// text field is committed, or a preset is picked.
    /// </summary>
    /// <remarks>
    /// This is the callback to hang expensive work off - saving, recoloring a document, a network call -
    /// since <see cref="OnColorChange"/> fires for every frame of a drag while this one fires once at the end of it.
    /// </remarks>
    [Parameter] public EventCallback<BitColorChangeEventArgs> OnChangeEnd { get; set; }

    /// <summary>
    /// Callback for when the color changed, carrying it in every notation along with its alpha. It fires on
    /// every step of a drag.
    /// </summary>
    /// <remarks>
    /// The base <see cref="BitInputBase{TValue}.OnChange"/> reports the same moves with the value alone; this one
    /// also reports a move of the alpha that the value's notation has no room for.
    /// </remarks>
    [Parameter] public EventCallback<BitColorChangeEventArgs> OnColorChange { get; set; }

    /// <summary>
    /// The colors offered as a row of one-click swatches under the picker, in any of the notations the
    /// <see cref="BitInputBase{TValue}.Value"/> parameter accepts.
    /// </summary>
    /// <remarks>
    /// A swatch that carries its own alpha - an <c>rgba()</c> or an eight-digit hex - applies that alpha too,
    /// so a palette can offer the same hue at several transparencies.
    /// </remarks>
    [Parameter] public IEnumerable<string>? Presets { get; set; }

    /// <summary>
    /// How many preset swatches are laid out per row. Left unset they simply wrap, filling the width of
    /// the picker; setting it lays them out on a grid instead, which is what keeps a palette meant to be
    /// read in columns - a hue per column, a shade per row - in the arrangement it was written in.
    /// </summary>
    [Parameter] public int? PresetsPerRow { get; set; }

    /// <summary>
    /// Whether to show a slider for editing alpha value.
    /// </summary>
    [Parameter] public bool ShowAlphaSlider { get; set; }

    /// <summary>
    /// Whether to show the contrast readout: how far the picked color stands from the
    /// <see cref="ContrastColor"/> it will be read on, and whether that clears the WCAG bar for text.
    /// </summary>
    /// <remarks>
    /// It answers the question a color is usually being picked to settle - "can this be read?" - at the
    /// moment it is being picked, rather than after the page has shipped and an audit has failed.
    /// </remarks>
    [Parameter] public bool ShowContrast { get; set; }

    /// <summary>
    /// Whether to show the button that opens the browser's eyedropper to sample a color from anywhere on
    /// the screen.
    /// </summary>
    /// <remarks>
    /// The eyedropper is a Chromium-only browser feature. The button is only rendered where the browser
    /// actually provides one, so the picker never offers a control that cannot work.
    /// </remarks>
    [Parameter] public bool ShowEyeDropper { get; set; }

    /// <summary>
    /// Whether to show the hue slider. It is on by default, since the hue is what the saturation-brightness
    /// area is a shade of; turning it off pins the picker to one hue, which is what a tint picker for a brand
    /// color is.
    /// </summary>
    [Parameter] public bool ShowHueSlider { get; set; } = true;

    /// <summary>
    /// Whether to show the hexadecimal and Red-Green-Blue text fields, which is how an exact color is
    /// entered or read off without hunting for it on the gradient.
    /// </summary>
    [Parameter] public bool ShowInputs { get; set; }

    /// <summary>
    /// Whether to show the button that moves the text fields from one set of channels to the next -
    /// hexadecimal with RGB, hexadecimal alone, RGB alone, HSL, HSV - so the user can type the color in
    /// whichever model they are thinking in rather than the one the page picked for them.
    /// </summary>
    [Parameter] public bool ShowInputsModeSwitch { get; set; }

    /// <summary>
    /// Whether to show color preview box.
    /// </summary>
    [Parameter] public bool ShowPreview { get; set; }

    /// <summary>
    /// Whether to show the saturation-brightness area, the gradient the shade is dragged out of. It is on by
    /// default, since it is what makes the panel a picker rather than a list.
    /// </summary>
    /// <remarks>
    /// Turning it off is what makes a palette picker: a row of <see cref="Presets"/>, or the text fields, with
    /// none of the gradient above them. The color the picker is on is unaffected either way - the area is a way
    /// of choosing it, not where it is kept - and whichever control is left first takes the focus in its place.
    /// </remarks>
    [Parameter] public bool ShowSaturationArea { get; set; } = true;

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations or
    /// those of any other validator of the form - at the foot of the picker, where <see cref="ErrorMessage"/> goes, so
    /// an <c>EditForm</c> needs no <c>ValidationMessage</c> component beside it. Every control that holds the color -
    /// the gradient, the sliders and the text fields - references them through its aria-describedby attribute, so
    /// they are read out whenever one of them takes the focus.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it is
    /// set. Unlike an ErrorMessage, the messages are not announced through the live region of the picker: a submit
    /// validates every field of the form at once, and a message from each of them read out in a row would bury the
    /// form under its own errors - the control that takes the focus says what is wrong with the color. A picker that
    /// validates nothing (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// The size of the color picker.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-ColorPicker-*</c> size variables (width, font and caption sizes,
    /// saturation height, thumb, track, button, icon, preview and swatch sizes); left unset, the picker is medium
    /// unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder] public BitSize? Size { get; set; }

    /// <summary>
    /// Every piece of text the picker writes for itself: the accessible names of its controls, the captions
    /// of its fields, and the sentences it announces the color with.
    /// </summary>
    /// <remarks>
    /// A color picker is mostly gradient, so nearly everything it tells a screen reader is text it writes
    /// rather than text a consumer hands it - which makes this the parameter that translates it. An unset
    /// property keeps its English default, and the object cascades through <see cref="BitColorPickerParams"/>,
    /// so an application usually sets it once rather than per picker.
    /// </remarks>
    [Parameter] public BitColorPickerStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitColorPicker.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitColorPickerClassStyles? Styles { get; set; }



    /// <summary>
    /// The current color in six-digit hexadecimal notation, e.g. <c>#FF0000</c>.
    /// </summary>
    public string Hex => _color.Hex;

    /// <summary>
    /// The current color in eight-digit hexadecimal notation, whose last pair is the alpha channel,
    /// e.g. <c>#FF000080</c>.
    /// </summary>
    public string HexAlpha => _color.HexAlpha;

    /// <summary>
    /// The current color in functional RGB notation, e.g. <c>rgb(255,0,0)</c>.
    /// </summary>
    public string Rgb => _color.Rgb;

    /// <summary>
    /// The current color in functional RGB notation with its alpha channel, e.g. <c>rgba(255,0,0,0.5)</c>.
    /// </summary>
    public string Rgba => _color.Rgba;

    /// <summary>
    /// The current color as hue (0-360), saturation and lightness (both 0-1).
    /// </summary>
    public (double Hue, double Saturation, double Lightness) Hsl => _color.Hsl;

    /// <summary>
    /// The current color as hue (0-360), saturation and value (both 0-1).
    /// </summary>
    public (double Hue, double Saturation, double Value) Hsv => _color.Hsv;

    /// <summary>
    /// The current color as hue (0-360), whiteness and blackness (both 0-1).
    /// </summary>
    public (double Hue, double Whiteness, double Blackness) Hwb => _color.Hwb;

    /// <summary>
    /// The current color as Oklab lightness (0-1), chroma (0 to about 0.4) and hue (0-360).
    /// </summary>
    public (double Lightness, double Chroma, double Hue) Oklch => _color.Oklch;

    /// <summary>
    /// The current color said in words, e.g. <c>light vibrant blue</c>. It is what the picker announces to
    /// a screen reader, and it is public because a page showing the color elsewhere usually wants to name
    /// it the same way.
    /// </summary>
    public string ColorDescription => _color.ColorDescription;

    /// <summary>
    /// Moves the focus to the picker, landing on the saturation-brightness area - the one control that
    /// announces the whole color, and the element <see cref="AutoFocus"/> targets on the first render.
    /// </summary>
    /// <remarks>
    /// This is what a picker revealed rather than rendered - opened in a popover, switched to in a tab,
    /// added to a list - is focused with, since AutoFocus only fires once. A picker built without that area -
    /// see <see cref="ShowSaturationArea"/> - hands the focus to whichever of its controls comes first
    /// instead, so a palette picker is focused the same way. A disabled picker is not in the tab order and is
    /// left alone; a read-only one is, and takes the focus like any other. The value travels through a hidden
    /// input nobody is meant to land on, so this is what the focus goes to in its place.
    /// </remarks>
    public override ValueTask FocusAsync() => Disabled ? ValueTask.CompletedTask : FocusFirstAsync(false);

    /// <inheritdoc cref="FocusAsync()"/>
    /// <param name="preventScroll">Whether the browser should leave the page where it is rather than scroll the
    /// focused control into view.</param>
    public override ValueTask FocusAsync(bool preventScroll) => Disabled ? ValueTask.CompletedTask : FocusFirstAsync(preventScroll);

    /// <summary>
    /// Moves the focus to the first control the picker actually renders, in the order they are rendered in.
    /// Every part above the text fields is optional, so the area a picker is normally focused at is not
    /// always there to be focused.
    /// </summary>
    private ValueTask FocusFirstAsync(bool preventScroll)
    {
        if (ShowSaturationArea) return _saturationPickerRef.FocusAsync(preventScroll);

        // Everything below carries the native disabled attribute on a picker with nowhere to report a change
        // to, and a disabled element cannot take the focus. The inputs mode switch is the exception: it moves
        // which numbers the color is read as rather than the color, so it is enabled wherever the picker is.
        if (_IsInputDisabled is false)
        {
            if (ShowHueSlider) return _hueInputRef.FocusAsync(preventScroll);

            if (ShowAlphaSlider) return _alphaSliderRef.FocusAsync(preventScroll);

            if (_ShowEyeDropper) return _eyeDropperRef.FocusAsync(preventScroll);

            if (ShowInputs)
            {
                // The alpha field is not a case of its own: it is only rendered beside the alpha slider,
                // which would have taken the focus above.
                if (_ShowHexField) return _hexInputRef.FocusAsync(preventScroll);

                if (_ChannelFields.Length > 0) return _channelInputRefs[0].FocusAsync(preventScroll);
            }
        }

        if (ShowInputs && ShowInputsModeSwitch) return _inputsModeSwitchRef.FocusAsync(preventScroll);

        // The palette is the last part of the panel, and it is entered at the swatch the picker is already
        // on - the same one a Tab would land on.
        if (_IsInputDisabled is false && _presetRefs.Length > 0)
        {
            return _presetRefs[Math.Clamp(_PresetTabStop, 0, _presetRefs.Length - 1)].FocusAsync(preventScroll);
        }

        return ValueTask.CompletedTask;
    }



    [JSInvokable(nameof(HandlePointerMove))]
    public Task HandlePointerMove(double x, double y) => UpdateColorAsync(x, y);

    [JSInvokable(nameof(HandlePointerUp))]
    public async Task HandlePointerUp()
    {
        if (_dragged is false) return;

        _dragged = false;

        await ChangeAsync(final: true, notifyChange: false);
    }



    protected override string RootElementClass => "bit-clp";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(ReadOnly, "bit-clp-rdl");

        parts.Add(_IsRequired, "bit-clp-req");

        // Size publishes nothing while it is unset, which is what lets the stylesheet tell a default from a choice:
        // the public --bit-ColorPicker-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Size(Size, "bit-clp"));
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override async Task OnInitializedAsync()
    {
        _onHueSliderPointerDown = EventCallback.Factory.Create<PointerEventArgs>(new object(), HoldHueSlider);
        _onAlphaSliderPointerDown = EventCallback.Factory.Create<PointerEventArgs>(new object(), HoldAlphaSlider);

        // The cascade is read here as well as in OnParametersSet, since DefaultInputsMode is only acted on
        // while the picker initializes and a cascaded one applied there alone would arrive one lifecycle
        // step after the mode it is the default for has already been settled.
        CascadingParameters?.UpdateParameters(this);

        SetDefaultValue();

        if (InputsModeHasBeenSet is false && DefaultInputsMode.HasValue)
        {
            await AssignInputsMode(DefaultInputsMode.Value);
        }

        await base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        // Applied before anything is read off the parameters, so a Format, an InputsMode or a palette that
        // arrives through the cascade is in place by the time the color is parsed against it.
        CascadingParameters?.UpdateParameters(this);

        // The live region is only rendered for a picker that is wired to say something through it - one whose
        // ErrorMessage, ErrorMessageTemplate or ErrorMessageAriaLabel is written at all, even as a null for now - so a
        // form full of plain pickers does not carry an empty live region per picker. A label a BitParams hands down is
        // not written by the markup, yet it is said out of the region the moment Invalid turns on, so holding one
        // wires the picker too. Once there it stays, since it has to be on the page before the text that is meant to
        // be announced out of it.
        // A text a BitParams hands down before there is a region is held back until the region is on the page.
        _hasLiveRegion = _hasLiveRegion
                         || HasNotBeenSet(nameof(ErrorMessage)) is false
                         || HasNotBeenSet(nameof(ErrorMessageTemplate)) is false
                         || HasNotBeenSet(nameof(ErrorMessageAriaLabel)) is false
                         || HoldLiveText(_ErrorLiveText)
                         || ErrorMessageAriaLabel.HasValue();

        var first = _initialized is false;

        // A parameter is only re-applied when it actually differs from the value this instance last
        // consumed - which is also the value it last produced - so that the strings the picker writes back
        // out do not get re-parsed as if the consumer had pushed a new color in. While the picker is
        // half-way through publishing one, that comparison cannot be made at all: see _publishing.
        var alphaChanged = _publishing is false && AlphaHasBeenSet && (first || Alpha != _alphaParam);
        // A DefaultValue is a color pushed in like a bound one, but only ever on the first pass: after that, the
        // value of an unbound picker is the one it wrote itself.
        var colorChanged = _publishing is false && (first ? (ValueHasBeenSet || DefaultValueHasBeenSet)
                                                          : (ValueHasBeenSet && Value != _colorParam));

        if (alphaChanged)
        {
            _alphaParam = Alpha;
        }

        if (colorChanged)
        {
            _colorParam = Value;

            // An unrecognized string - or none at all - leaves the picker on white rather than throwing, the same
            // white it starts on, so a half-typed color bound from a text field cannot break the page.
            _color.Parse(Value, (alphaChanged || first) ? Alpha : _color.A);
        }
        else if (alphaChanged)
        {
            _color.A = Alpha;
        }

        _format = Format ?? BitInternalColor.DetectFormat(_colorParam) ?? BitColorFormat.Rgb;

        // With nothing bound to them, the Value and Alpha parameters still report what the picker is on, so
        // that a @ref'd or uncontrolled picker can be read without a binding - and so that the color is
        // written in the requested Format from the very first render. A bound value is the consumer's and is
        // never rewritten here: a null one stays null, which is what keeps a required picker invalid until a
        // color has been picked.
        if (ValueHasBeenSet is false)
        {
            var formatted = _color.ToString(_format);

            if (Value != formatted)
            {
                Value = formatted;
                _colorParam = formatted;
            }
        }

        // A color string can carry its own alpha, which then also becomes the answer this parameter gives.
        if (AlphaHasBeenSet is false && Alpha != _color.A)
        {
            Alpha = _color.A;
            _alphaParam = Alpha;
        }

        _initialized = true;

        base.OnParametersSet();
    }

    protected override async Task OnParametersSetAsync()
    {
        // Only a Format the app switched asks for the value to be rewritten. With none set, the notation is read off
        // the value itself, so a color pushed in from outside in another notation moves it too - and rewriting that
        // value would hand the consumer back a string it never wrote ("tomato" as rgb(), "#0f8" as #00FF88).
        var formatSwitched = _formatParamRead && Format != _formatParam;

        _formatParam = Format;
        _formatParamRead = true;

        // A Format switched at runtime rewrites the value that is already bound, rather than leaving it in
        // the old notation until the user happens to touch the picker again.
        if (_formatEmitted != _format)
        {
            var emitted = _formatEmitted;

            _formatEmitted = _format;

            // A bound value that holds no color has nothing to rewrite: the white the picker shows in its place is
            // not a color anyone picked, and writing it back would satisfy a required picker on its own.
            if (emitted is not null && formatSwitched && (ValueHasBeenSet is false || Value.HasValue()))
            {
                await ChangeAsync(notifyChange: false);
            }
        }

        await base.OnParametersSetAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        var presetsToRegister = _presetItems.Count > 0 && _presetKeysRegistered is false;

        if (_presetItems.Count == 0)
        {
            // The container the registration lives on is gone with the palette, so the next one has to ask
            // for it again.
            _presetKeysRegistered = false;
        }

        // The drag listeners belong to the gradient rather than to the picker, and the gradient is one of the
        // parts a picker can be built without. Gone with it is the element they were attached to, so they are
        // released here rather than waiting for the whole picker to go.
        if (ShowSaturationArea is false && _pointerRegistered)
        {
            _pointerRegistered = false;

            await ReleasePointerAsync();
        }

        // And registered on the render the gradient appears on rather than on the first render, so a palette
        // picker that is later given its gradient back is dragged like any other.
        var pointerToRegister = ShowSaturationArea && _pointerRegistered is false;

        if (firstRender is false && pointerToRegister is false && presetsToRegister is false && (_eyeDropperChecked || ShowEyeDropper is false)) return;

        try
        {
            if (pointerToRegister)
            {
                _pointerRegistered = true;

                // A fresh reference every time, because releasing the listeners releases this one with them:
                // the JavaScript side disposes the object it was given along with the controller holding it,
                // so a picker that gets its gradient back cannot be registered with the same one again.
                _dotnetObj = DotNetObjectReference.Create(this);

                _abortControllerId = await _js.BitColorPickerSetup(_dotnetObj, _saturationPickerRef, nameof(HandlePointerMove), nameof(HandlePointerUp));
            }

            if (firstRender)
            {
                // The autofocus attribute is only honored for elements that are in the initial document, so
                // a picker rendered into a page that is already up has to ask for the focus itself.
                if (AutoFocus && Disabled is false)
                {
                    await FocusFirstAsync(false);
                }
            }

            if (presetsToRegister)
            {
                _presetKeysRegistered = true;

                await _js.BitUtilsRegisterPreventKeys(_presetsRef, _presetNavigationKeys);
            }

            if (ShowEyeDropper && _eyeDropperChecked is false)
            {
                // Asked once, on the first render that asks for the eyedropper, because the answer is a browser
                // capability rather than a parameter: it cannot be known while prerendering, and it cannot change
                // afterwards. A picker that only turns the button on later still gets its answer then.
                _eyeDropperChecked = true;

                _eyeDropperSupported = await _js.BitColorPickerIsEyeDropperSupported();

                if (_eyeDropperSupported)
                {
                    StateHasChanged();
                }
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }



    /// <summary>
    /// Whether a color the picker moved to would have anywhere to go. A Value bound one way, with no callback
    /// beside it, is a value the consumer owns and the picker cannot write back to.
    /// </summary>
    private bool _HasNowhereToReport => ValueHasBeenSet
                                     && ValueChanged.HasDelegate is false
                                     && OnChange.HasDelegate is false
                                     && OnColorChange.HasDelegate is false
                                     && OnChangeEnd.HasDelegate is false;

    /// <summary>
    /// Whether the picker asks for a value: a disabled or read-only one asks for nothing, since nobody can give
    /// it one.
    /// </summary>
    private bool _IsRequired => Required && Disabled is false && ReadOnly is false;

    /// <summary>
    /// Whether a gesture is allowed to move the color. A one-way bound Value has nowhere to report a change
    /// to, so the picker becomes a display of that value instead of pretending to accept edits.
    /// </summary>
    private bool _IsInteractive => Disabled is false && ReadOnly is false && _HasNowhereToReport is false;

    /// <summary>
    /// Whether the picker is showing a color it will not let anyone change, while still being a picker.
    /// </summary>
    /// <remarks>
    /// This is the state the controls declare rather than leave: <c>aria-readonly</c> on the widgets that
    /// hold a value, the native <c>readonly</c> on the text fields, <c>aria-disabled</c> on the buttons that
    /// would change the color. All of them keep their place in the tab order, because the color is the thing
    /// a read-only picker is there to show and the controls are what announce it.
    /// </remarks>
    private bool _IsReadOnly => Disabled is false && ReadOnly;

    /// <summary>
    /// Only the disabled picker leaves the tab order. A read-only one is still showing a color, and its
    /// controls are what announce that color, so taking them out of the tab order would put it out of reach
    /// of a keyboard or a screen reader. They declare the read-only state instead, and refuse the gesture in
    /// the handlers.
    /// </summary>
    private string _TabIndex => Disabled ? "-1" : (TabIndex ?? "0");

    /// <summary>
    /// The accessible name of a picker that is named by nothing else (see <see cref="GetRootName"/>): the color
    /// itself spelled out, since a gradient carries no text a screen reader could read instead.
    /// </summary>
    /// <remarks>
    /// The color is both named and spelled out in channels. The name is what actually tells someone which
    /// color the picker has landed on - "Red 77 Green 127 Blue 179" is three numbers nobody can picture -
    /// while the channels are what they need once they are adjusting it rather than reading it.
    /// </remarks>
    private string _ColorAriaLabel
    {
        get
        {
            var strings = _Strings;

            return ShowAlphaSlider
                ? string.Format(CultureInfo.InvariantCulture, strings.PickerLabelWithAlphaFormat,
                                _color.ColorDescription, _color.R, _color.G, _color.B, Math.Round(_color.A * 100))
                : string.Format(CultureInfo.InvariantCulture, strings.PickerLabelFormat,
                                _color.ColorDescription, _color.R, _color.G, _color.B);
        }
    }

    /// <summary>
    /// The saturation-brightness area is a two-dimensional slider, which no ARIA role describes on its own.
    /// It is exposed as a slider whose value is the saturation, with the brightness - and the resulting color -
    /// carried in the value text, and named as a 2D slider so that assistive technologies announce both axes.
    /// </summary>
    private string _SaturationValueText
    {
        get
        {
            var (_, saturation, value) = _color.Hsv;

            return string.Format(CultureInfo.InvariantCulture, _Strings.SaturationValueFormat,
                                 _color.ColorDescription, Math.Round(saturation * 100), Math.Round(value * 100), _color.Hex);
        }
    }

    private string _SaturationValueNow => Math.Round(_color.Hsv.Saturation * 100).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The fully saturated, fully bright form of the current hue, which is the background the white and
    /// black gradients of the area are laid over.
    /// </summary>
    private string _SaturationPickerStyle
    {
        get
        {
            var (r, g, b) = BitInternalColor.ToRgb(_color.Hsv.Hue, 1, 1);

            return FormattableString.Invariant($"background-color:rgb({r},{g},{b});{Styles?.SaturationPicker}");
        }
    }

    /// <summary>
    /// The position of the thumb, as a percentage of the area rather than a pixel offset, so that it stays
    /// on its color when the picker is resized without anything having to measure the element.
    /// The inline-start edge is the unsaturated one, which puts it on the right in a right-to-left picker.
    /// </summary>
    private string _SaturationThumbStyle
    {
        get
        {
            var (_, saturation, value) = _color.Hsv;

            return FormattableString.Invariant($"inset-inline-start:{saturation * 100}%;top:{(1 - value) * 100}%;background-color:{_color.Rgb};{Styles?.SaturationThumb}");
        }
    }

    private string _HueValue => _color.Hsv.Hue.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// What the hue slider announces. A bare number would be read as a position on an unnamed scale, so the
    /// unit the scale is actually in - degrees around the color wheel - is spelled out with it.
    /// </summary>
    private string _HueValueText
    {
        get
        {
            var hue = _color.Hsv.Hue;

            return string.Format(CultureInfo.InvariantCulture, _Strings.HueValueFormat, Math.Round(hue), BitInternalColor.HueDescription(hue));
        }
    }

    private string _AlphaValueText => string.Format(CultureInfo.InvariantCulture, _Strings.AlphaValueFormat, _AlphaPercentValue);

    private string _AlphaValue => _color.A.ToString(CultureInfo.InvariantCulture);

    // The value the hue slider and the one the alpha slider were rendered with when a pointer pressed it, each held for
    // as long as its own press lasts. WebKit fires no change event at the release of a range input whose value was
    // written after the last move of the drag - which is where the render of an earlier step lands, a round trip behind
    // the pointer - so OnChangeEnd would be lost there; a slider under a pointer is therefore not written to until its
    // press is over. The thumb it draws is its own, so it follows the pointer in the meantime all the same. The two are
    // held apart, so the release of one - and the render it causes - never writes into the other while it is pressed.
    // A press released off the slider can reach it with neither a pointerup nor a change, so the color the presses
    // themselves last left the picker on is kept with the values: once the color has moved by anything else - a Value
    // pushed in, a hex typed, the saturation area dragged - the presses are over, and the holds are let go of (see
    // DropStaleSliderHolds).
    private string? _heldHueValue;
    private string? _heldAlphaValue;
    private ((double Hue, double Saturation, double Value) Hsv, double A) _sliderPressColor;

    // Bound to a receiver that is not the component, so the press costs no render: nothing changes until it moves.
    private EventCallback<PointerEventArgs> _onHueSliderPointerDown;
    private EventCallback<PointerEventArgs> _onAlphaSliderPointerDown;

    private string _HueSliderValue
    {
        get
        {
            DropStaleSliderHolds();

            return _heldHueValue ?? _HueValue;
        }
    }

    private string _AlphaSliderValue
    {
        get
        {
            DropStaleSliderHolds();

            return _heldAlphaValue ?? _AlphaValue;
        }
    }

    private void DropStaleSliderHolds()
    {
        if (_heldHueValue is null && _heldAlphaValue is null) return;

        if (_sliderPressColor.Hsv != _color.Hsv || _sliderPressColor.A != _color.A)
        {
            _heldHueValue = _heldAlphaValue = null;
        }
    }

    private void HoldHueSlider()
    {
        DropStaleSliderHolds();

        _heldHueValue ??= _HueValue;
        _sliderPressColor = (_color.Hsv, _color.A);
    }

    private void HoldAlphaSlider()
    {
        DropStaleSliderHolds();

        _heldAlphaValue ??= _AlphaValue;
        _sliderPressColor = (_color.Hsv, _color.A);
    }

    // A move of a slider under a press is the presses' own, and keeps the holds.
    private void FollowSliderPress()
    {
        if (_heldHueValue is null && _heldAlphaValue is null) return;

        _sliderPressColor = (_color.Hsv, _color.A);
    }

    // The re-render these cause is what writes into the slider the value its press held back; the other slider, still
    // pressed, keeps rendering the value it holds, which is the one it was last rendered with.
    private void ReleaseHueSlider()
    {
        _heldHueValue = null;
    }

    private void ReleaseAlphaSlider()
    {
        _heldAlphaValue = null;
    }

    private string _AlphaPercentValue => Math.Round(_color.A * 100).ToString(CultureInfo.InvariantCulture);

    private bool _ShowEyeDropper => ShowEyeDropper && _eyeDropperSupported;

    /// <summary>
    /// Whether the controls carry the native <c>disabled</c> attribute, which is what takes them out of the
    /// interaction and out of the tab order.
    /// </summary>
    /// <remarks>
    /// Two pickers are not there to be operated at all. The disabled one says so, and looks it. The one whose
    /// Value is bound one way with no callback beside it does not: it looks like an ordinary picker and only
    /// has nowhere to report a change to, and a native range moves its own thumb - and a text field keeps
    /// what was typed into it - before any handler is reached, so it would be left showing a value it is not
    /// on. A read-only picker is neither: it is still showing a color to be read, so it keeps its controls
    /// focusable and puts back whatever a key moved (see <see cref="RestoreInputAsync"/>).
    /// </remarks>
    private bool _IsInputDisabled => Disabled || _HasNowhereToReport;

    private string _HexValue => ShowAlphaSlider ? _color.HexAlpha : _color.Hex;

    /// <summary>
    /// The three channel fields of the inputs row, each carrying the index the change handler switches on,
    /// the name its element id is built from, the caption and tooltip it is labelled with, its current value
    /// and the top of its range. Which three they are is what <see cref="InputsMode"/> decides; the
    /// hexadecimal field is rendered on its own since it is a text field rather than a number one.
    /// </summary>
    /// <remarks>
    /// The name is not the caption: the id has to stay the same in every language - it is what ties the
    /// label to its input, and what keys the field across a change of mode - while the caption and the
    /// tooltip are both translated, since "R" is as much an English word for red as "Red" is.
    /// </remarks>
    private (int Index, string Name, string Caption, string Title, string Value, int Max)[] _ChannelFields
    {
        get
        {
            var strings = _Strings;

            switch (InputsMode)
            {
                case BitColorInputsMode.Hex:
                    return [];

                case BitColorInputsMode.Hsl:
                    {
                        var (hue, saturation, lightness) = _color.Hsl;

                        return
                        [
                            (0, "h", strings.HueFieldLabel, strings.HueLabel, Rounded(hue), 360),
                            (1, "s", strings.SaturationFieldLabel, strings.SaturationLabel, Percent(saturation), 100),
                            (2, "l", strings.LightnessFieldLabel, strings.LightnessLabel, Percent(lightness), 100)
                        ];
                    }

                case BitColorInputsMode.Hsv:
                    {
                        var (hue, saturation, value) = _color.Hsv;

                        return
                        [
                            (0, "h", strings.HueFieldLabel, strings.HueLabel, Rounded(hue), 360),
                            (1, "s", strings.SaturationFieldLabel, strings.SaturationLabel, Percent(saturation), 100),
                            (2, "v", strings.BrightnessFieldLabel, strings.BrightnessLabel, Percent(value), 100)
                        ];
                    }

                default:
                    return
                    [
                        (0, "r", strings.RedFieldLabel, strings.RedLabel, _color.R.ToString(CultureInfo.InvariantCulture), 255),
                        (1, "g", strings.GreenFieldLabel, strings.GreenLabel, _color.G.ToString(CultureInfo.InvariantCulture), 255),
                        (2, "b", strings.BlueFieldLabel, strings.BlueLabel, _color.B.ToString(CultureInfo.InvariantCulture), 255)
                    ];
            }
        }
    }

    /// <summary>
    /// What the inputs mode switch calls the mode the fields are currently in. The enum name is not it: it is
    /// English and it is written the way C# names things (<c>HexRgb</c>), while the switch is both read out
    /// and hovered, so every mode is named by a text of its own that a translation can rewrite.
    /// </summary>
    private string _InputsModeLabel => InputsMode switch
    {
        BitColorInputsMode.Hex => _Strings.HexModeLabel,
        BitColorInputsMode.Rgb => _Strings.RgbModeLabel,
        BitColorInputsMode.Hsl => _Strings.HslModeLabel,
        BitColorInputsMode.Hsv => _Strings.HsvModeLabel,
        _ => _Strings.HexRgbModeLabel
    };

    private bool _ShowHexField => InputsMode is BitColorInputsMode.HexRgb or BitColorInputsMode.Hex;

    private bool _HasLabel => LabelTemplate is not null || Label.HasValue();

    /// <summary>
    /// The strings the picker writes with, which is the consumer's object wherever there is one and the
    /// English defaults otherwise. The fallback is a single shared instance rather than one per picker,
    /// since nothing ever writes to it.
    /// </summary>
    private BitColorPickerStrings _Strings => Strings ?? _defaultStrings;

    private string _LabelId => $"{_Id}-label";

    /// <summary>
    /// The id of the contrast readout, which the saturation area points an <c>aria-describedby</c> at so the
    /// verdict is read out with the control it is about rather than waiting to be found further down.
    /// </summary>
    private string _ContrastId => $"{_Id}-contrast";

    /// <summary>
    /// The id of the error line, which is what the controls that hold the color point at while it is shown.
    /// </summary>
    private string _ErrorId => $"{_Id}-error";

    /// <summary>
    /// The id of the visually hidden <see cref="ErrorMessageAriaLabel"/>, which stands in for the error line.
    /// </summary>
    private string _ErrorLabelId => $"{_Id}-error-label";

    /// <summary>
    /// Whether the picker carries a visible error message, which is what the error line is rendered for.
    /// </summary>
    private bool _HasErrorMessage => ErrorMessageTemplate is not null || ErrorMessage.HasValue();

    /// <summary>
    /// The messages of the EditContext the error line shows (<see cref="ShowValidationMessage"/>), which only take it
    /// while the app has no message of its own there. They mark nothing themselves: the EditContext already has.
    /// </summary>
    private string? _ShownValidationMessage => ShowValidationMessage && _HasErrorMessage is false ? FieldValidationMessage : null;

    /// <summary>
    /// Whether the error line at the foot of the picker is rendered, for the app's own message or for the
    /// EditContext's.
    /// </summary>
    private bool _HasErrorLine => _HasErrorMessage || _ShownValidationMessage is not null;

    /// <summary>
    /// Whether the app itself has rejected the color of the picker, by the flag or by a message saying why.
    /// </summary>
    /// <remarks>
    /// A message saying what is wrong with the color is a rejection of it, so it marks the picker the same way the
    /// flag does instead of leaving a red line under a panel that still looks accepted.
    /// </remarks>
    protected override bool HasError => Invalid || _HasErrorMessage;

    /// <summary>
    /// Whether <see cref="ErrorMessageAriaLabel"/> speaks for the rejection on screen: a template, which wins over a
    /// plain message and is free to render anything at all, or the forced state without a message.
    /// </summary>
    /// <remarks>
    /// A whitespace label is no label - announcing it would leave the picker sounding accepted.
    /// </remarks>
    private bool _HasErrorAriaLabel => ErrorMessageAriaLabel.HasValue()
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
    private string? _ErrorLiveText => _HasErrorAriaLabel ? ErrorMessageAriaLabel
                                      : ErrorMessageTemplate is not null ? BitStrings.Current.InvalidInput
                                      : ErrorMessage.HasValue() ? ErrorMessage
                                      : null;

    /// <summary>
    /// What a control that holds the color is described by: the error line (or the label standing in for it) on every
    /// one of them, and the contrast readout on the first one only (see the markup).
    /// </summary>
    /// <remarks>
    /// What is wrong with the color comes first, since it is the more urgent thing to hear, then the verdict of the
    /// readout. The error is on every control rather than the first alone because every one of them carries
    /// aria-invalid, and a control that says it is invalid has to be able to say why. The forced state's label gives
    /// way to a message of the EditContext on screen, which is the text the reader can see.
    /// </remarks>
    private string? GetDescribedBy(bool withContrast)
    {
        return JoinTokenLists(
            _HasErrorAriaLabel && (_HasErrorMessage || _ShownValidationMessage is null) ? _ErrorLabelId
                : _HasErrorLine ? _ErrorId
                : null,
            withContrast && ShowContrast ? _ContrastId : null);
    }

    /// <summary>
    /// The aria-label and the aria-labelledby of the group, of which at most one is written. An explicit AriaLabel
    /// (or one the page splatted on) still wins, and a Label names the panel through the element it is rendered
    /// into; without one, an aria-labelledby the page splatted on is written back, since a null written after the
    /// splat would remove it. Only a picker with none of them falls back to spelling the color out on the group
    /// itself. Both are worked out in one pass, so each splatted attribute is looked up once per render.
    /// </summary>
    private (string? Label, string? LabelledBy) GetRootName()
    {
        var label = AriaLabelOverAttribute.HasValue() ? AriaLabelOverAttribute : GetSplattedAttribute("aria-label");

        if (label.HasValue()) return (label, null);

        if (_HasLabel) return (null, _LabelId);

        var labelledBy = GetSplattedAttribute("aria-labelledby");

        return labelledBy is not null ? (null, labelledBy) : (_ColorAriaLabel, null);
    }

    /// <summary>
    /// How far the picked color stands from the one it will be read on, on the WCAG 2 scale of 1 to 21.
    /// </summary>
    /// <remarks>
    /// A semi-transparent color is composited onto the background first, since a ratio taken against the
    /// color the user cannot actually see would be a reassuring answer to the wrong question.
    /// </remarks>
    private double _Contrast
    {
        get
        {
            // Parsed only when the background itself changes, since the readout is recomputed on every
            // frame of a drag and re-reading the same string on each of them would be work with nothing to
            // show for it.
            if (_contrastParam != ContrastColor || _contrastColor is null)
            {
                _contrastParam = ContrastColor;
                _contrastColor = new BitInternalColor(ContrastColor.HasValue() ? ContrastColor : "#FFFFFF");
            }

            var background = _contrastColor;

            var alpha = _color.A;

            var composited = new BitInternalColor((byte)Math.Round(_color.R * alpha + background.R * (1 - alpha)),
                                                  (byte)Math.Round(_color.G * alpha + background.G * (1 - alpha)),
                                                  (byte)Math.Round(_color.B * alpha + background.B * (1 - alpha)));

            return BitThemeColorContrast.GetContrastRatio(composited.Hex, background.Hex);
        }
    }

    // Two decimals, and none where there is nothing to say: "4.54:1" is the precision the WCAG thresholds
    // are stated to, and "21:1" reads better than "21.00:1".
    private static string FormatContrast(double ratio) => ratio.ToString("0.##", CultureInfo.InvariantCulture);

    // The fields hold whole numbers: a hue to the degree and a percentage to the point are already finer
    // than the gradient they stand next to can be dragged.
    private static string Rounded(double value) => Math.Round(value).ToString(CultureInfo.InvariantCulture);

    private static string Percent(double value) => Rounded(value * 100);

    private List<(string Value, string Style, string Description, BitInternalColor Color)> _presetItems = [];
    private ElementReference[] _presetRefs = [];
    private ElementReference _presetsRef;
    private bool _presetKeysRegistered;
    private int _presetFocusIndex;

    /// <summary>
    /// The keys the palette is walked with. They all scroll the page by default, which would carry the
    /// palette out from under the user while they are moving through it.
    /// </summary>
    private static readonly string[] _presetNavigationKeys = ["ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Home", "End"];

    /// <summary>
    /// The presets, each paired with the normalized color it stands for. Normalizing them is what lets a
    /// swatch be compared against the current color, and it also keeps the raw strings out of the style
    /// attribute they would otherwise be written into.
    /// </summary>
    /// <remarks>
    /// Rebuilt only when the palette itself changes, since a drag re-renders the picker on every frame and
    /// parsing the whole palette on each of them would be work with nothing to show for it. The comparison
    /// is by content rather than by reference, so a palette rebuilt into a new list of the same colors -
    /// which an inline collection in the markup does on every render - is recognized as the same one.
    /// </remarks>
    private List<(string Value, string Style, string Description, BitInternalColor Color)> _Presets
    {
        get
        {
            if (Presets is null)
            {
                if (_presetItems.Count > 0)
                {
                    _presetItems = [];

                    // The references go with the swatches they were captured from. Left behind, they are
                    // references to elements that are no longer on the page, and focusing one - which is what
                    // a picker with nothing else focusable does - throws rather than doing nothing.
                    _presetRefs = [];
                }

                return _presetItems;
            }

            if (Presets.SequenceEqual(_presetItems.Select(p => p.Value)) is false)
            {
                _presetItems = Presets.Select(p =>
                {
                    var color = new BitInternalColor(p);

                    return (p, $"--bit-clp-prt-clr:{color.Rgba};", color.ColorDescription, color);
                }).ToList();

                _presetRefs = new ElementReference[_presetItems.Count];
                _presetFocusIndex = 0;
            }

            return _presetItems;
        }
    }

    /// <summary>
    /// Whether a swatch is the one the picker is currently on.
    /// </summary>
    /// <remarks>
    /// A swatch that carries no alpha of its own is picked onto whatever alpha the picker is already on, so
    /// it is the swatch the picker is on whenever the RGB matches - comparing its opaque alpha too would
    /// leave a semi-transparent picker showing nothing as selected. One that does carry an alpha names a
    /// transparency of its own, and is only on when that matches.
    /// </remarks>
    private bool IsPresetSelected(BitInternalColor preset)
    {
        return preset.R == _color.R
            && preset.G == _color.G
            && preset.B == _color.B
            && (preset.HasParsedAlpha is false || preset.A == _color.A);
    }

    /// <summary>
    /// The one swatch of the palette that is in the tab order. A palette is a set of alternatives, not a
    /// queue of controls, so it takes one Tab to reach and the arrow keys to move within - otherwise a
    /// thirty-color palette would put thirty tab stops between the picker and whatever comes after it.
    /// </summary>
    private int _PresetTabStop
    {
        get
        {
            // Entering the palette lands on the color the picker is already on wherever there is one, which
            // is both the swatch the user is most likely looking for and the one they can see is current.
            var selected = _presetItems.FindIndex(p => IsPresetSelected(p.Color));

            return selected >= 0 ? selected : Math.Clamp(_presetFocusIndex, 0, Math.Max(_presetItems.Count - 1, 0));
        }
    }



    private async Task UpdateColorAsync(double x, double y)
    {
        if (_IsInteractive is false) return;

        // The area is measured from its inline-start edge (the script mirrors the pointer in a right-to-left
        // picker, whatever made it one), which is where the saturation axis starts.
        var before = _color.Hsv;

        _color.Update(before.Hue, x, 1 - y, _color.A);

        // A pointer that has not left the color it is already on - a press that lands on the thumb, or a
        // move along an edge the position is clamped against - has nothing to report.
        if (_color.Hsv == before) return;

        _dragged = true;

        await ChangeAsync();
    }

    private async Task HandleOnSaturationKeyDown(KeyboardEventArgs e)
    {
        if (_IsInteractive is false) return;

        // A key pressed with a modifier on it belongs to the browser or to the operating system - Ctrl+Home
        // goes to the top of the page, Alt+Left goes back - and the JavaScript side leaves those alone rather
        // than preventing them. Moving the color as well would answer one press with two actions.
        if (e.CtrlKey || e.AltKey || e.MetaKey) return;

        var (hue, saturation, value) = _color.Hsv;

        // Holding Shift - and the Page keys, which need no modifier for it - moves a tenth of the area at a
        // time, so crossing it costs ten presses instead of a hundred.
        var step = (e.ShiftKey || e.Key is "PageUp" or "PageDown") ? 0.1 : 0.01;
        // The direction the area is laid out in, a page's or a content's included, read only for the keys that
        // act on it since one Dir does not name costs a round trip.
        var rtl = await IsRtlArrowAsync(_js, e.Key, _saturationPickerRef);

        var newSaturation = e.Key switch
        {
            "ArrowRight" => saturation + (rtl ? -step : step),
            "ArrowLeft" => saturation + (rtl ? step : -step),
            "Home" => 0d,
            "End" => 1d,
            _ => saturation
        };

        var newValue = e.Key switch
        {
            "ArrowUp" or "PageUp" => value + step,
            "ArrowDown" or "PageDown" => value - step,
            _ => value
        };

        // Compared after clamping, so a key pressed against the edge the color already sits on reports
        // no change at all rather than one that turns out to move nothing.
        newSaturation = Math.Clamp(newSaturation, 0, 1);
        newValue = Math.Clamp(newValue, 0, 1);

        if (newSaturation == saturation && newValue == value) return;

        _color.Update(hue, newSaturation, newValue, _color.A);

        // A keypress is a whole gesture on its own, so it commits rather than merely previewing.
        await ChangeAsync(final: true);
    }

    // A native range fires input while it is dragged and change once it is released, which is exactly the
    // OnColorChange / OnChangeEnd pair. The last input and the change carry the same value though, so the second
    // of them only ends the gesture - it does not report a change that has already been reported.
    private async Task HandleOnHueInput(ChangeEventArgs args, bool final)
    {
        // The change that ends a drag ends its press as well, released off the slider or not.
        if (final) ReleaseHueSlider();

        // A read-only picker keeps its sliders focusable, and a native range has no readonly state to refuse
        // an arrow key with, so the thumb has already moved by the time this runs and is put back here. The
        // renderer would not do it: the value it last rendered has not changed.
        if (_IsInteractive is false)
        {
            await RestoreInputAsync(_hueInputRef, args.Value as string, _HueValue);
            return;
        }

        if (TryReadNumber(args.Value, out var hue) is false) return;

        var before = _color.Hsv;

        _color.Update(hue, before.Saturation, before.Value, _color.A);
        FollowSliderPress();

        await ChangeAsync(final, notifyChange: _color.Hsv != before);
    }

    private async Task HandleOnAlphaInput(ChangeEventArgs args, bool final)
    {
        if (final) ReleaseAlphaSlider();

        if (_IsInteractive is false)
        {
            await RestoreInputAsync(_alphaSliderRef, args.Value as string, _AlphaValue);
            return;
        }

        if (TryReadNumber(args.Value, out var alpha) is false) return;

        var before = _color.A;

        _color.A = alpha;
        FollowSliderPress();

        await ChangeAsync(final, notifyChange: _color.A != before);
    }

    private async Task HandleOnHexInput(ChangeEventArgs args)
    {
        if (_IsInteractive is false) return;

        var text = args.Value as string;
        var color = NormalizeHexField(text);

        // A field left in a state that is not a color simply does not commit, and the current color is put
        // back into it - which is less surprising than resetting the picker to white.
        if (BitInternalColor.IsValid(color) is false)
        {
            await RestoreInputAsync(_hexInputRef, text, _HexValue);
            return;
        }

        // Parsed onto the current alpha, so typing a six-digit hex into a semi-transparent color does not
        // silently make it opaque; an eight-digit one still brings its own alpha with it.
        _color.Parse(color, _color.A);

        await ChangeAsync(final: true);

        await RestoreInputAsync(_hexInputRef, text, _HexValue);
    }

    /// <summary>
    /// What the hexadecimal field is read as. The field is captioned "Hex", so the digits alone - the form a
    /// hex is usually copied out of a design tool in - are taken as one rather than refused for the missing
    /// '#'. Only a run of three, four, six or eight hex digits is completed: anything else - a keyword, an
    /// rgb() - is passed on as typed, so the field still takes every notation the picker reads.
    /// </summary>
    private static string? NormalizeHexField(string? text)
    {
        var trimmed = text?.Trim();

        if (trimmed is not { Length: 3 or 4 or 6 or 8 }) return trimmed;

        return trimmed.All(char.IsAsciiHexDigit) ? $"#{trimmed}" : trimmed;
    }

    private async Task HandleOnChannelInput(ChangeEventArgs args, int channel)
    {
        if (_IsInteractive is false) return;

        var typed = args.Value as string;

        if (TryReadNumber(args.Value, out var number) is false)
        {
            await RestoreInputAsync(_channelInputRefs[channel], typed, _ChannelFields[channel].Value);
            return;
        }

        switch (InputsMode)
        {
            case BitColorInputsMode.Hsl:
                ApplyHslChannel(channel, number);
                break;

            case BitColorInputsMode.Hsv:
                ApplyHsvChannel(channel, number);
                break;

            default:
                ApplyRgbChannel(channel, number);
                break;
        }

        await ChangeAsync(final: true);

        await RestoreInputAsync(_channelInputRefs[channel], typed, _ChannelFields[channel].Value);
    }

    private void ApplyRgbChannel(int channel, double number)
    {
        var value = (byte)Math.Clamp(Math.Round(number), 0, 255);

        _color.SetRgb(channel == 0 ? value : _color.R,
                      channel == 1 ? value : _color.G,
                      channel == 2 ? value : _color.B);
    }

    /// <summary>
    /// Only the edited channel is taken from the field; the other two are taken from the color itself
    /// rather than from the rounded numbers standing in their fields, so editing one of them does not
    /// quietly nudge the other two onto whole percentages.
    /// </summary>
    private void ApplyHslChannel(int channel, double number)
    {
        var (hue, saturation, lightness) = _color.Hsl;

        if (channel == 0) hue = number;
        else if (channel == 1) saturation = Math.Clamp(number / 100, 0, 1);
        else lightness = Math.Clamp(number / 100, 0, 1);

        // HSL and HSV share a hue but not a saturation, so the pair is converted rather than copied.
        var value = lightness + saturation * Math.Min(lightness, 1 - lightness);

        _color.Update(hue, value == 0 ? 0 : 2 * (1 - lightness / value), value, _color.A);
    }

    private void ApplyHsvChannel(int channel, double number)
    {
        var (hue, saturation, value) = _color.Hsv;

        if (channel == 0) hue = number;
        else if (channel == 1) saturation = number / 100;
        else value = number / 100;

        _color.Update(hue, saturation, value, _color.A);
    }

    private async Task HandleOnAlphaFieldInput(ChangeEventArgs args)
    {
        if (_IsInteractive is false) return;

        var typed = args.Value as string;

        if (TryReadNumber(args.Value, out var percent) is false)
        {
            await RestoreInputAsync(_alphaInputRef, typed, _AlphaPercentValue);
            return;
        }

        _color.A = percent / 100;

        await ChangeAsync(final: true);

        await RestoreInputAsync(_alphaInputRef, typed, _AlphaPercentValue);
    }

    /// <summary>
    /// Moves the text fields on to the next set of channels. It changes nothing about the color, only which
    /// numbers it is being read as, so a read-only picker still answers it - there is nothing to refuse.
    /// </summary>
    private async Task HandleOnInputsModeSwitchClick()
    {
        if (Disabled) return;

        await AssignInputsMode(InputsMode switch
        {
            BitColorInputsMode.HexRgb => BitColorInputsMode.Hex,
            BitColorInputsMode.Hex => BitColorInputsMode.Rgb,
            BitColorInputsMode.Rgb => BitColorInputsMode.Hsl,
            BitColorInputsMode.Hsl => BitColorInputsMode.Hsv,
            _ => BitColorInputsMode.HexRgb
        });
    }

    /// <summary>
    /// Puts the committed color back into a text field when what the user left in it is not what the picker
    /// ended up on - a value it refused, or one it normalized ("#0f0" into "#00FF00").
    /// </summary>
    /// <remarks>
    /// Re-rendering alone would not do it: the renderer compares the new value against the last one it
    /// rendered, not against what the user typed, so a value that has not moved leaves their text sitting in
    /// the field. The element is written to directly instead, which - unlike replacing it - leaves the field
    /// focused, so correcting a typo does not also cost the user their place in the panel.
    /// </remarks>
    private async Task RestoreInputAsync(ElementReference element, string? typed, string committed)
    {
        if (string.Equals(typed, committed, StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            await _js.BitUtilsSetProperty(element, "value", committed);
        }
        // The field is only ever written to from a handler the user has just raised on it, so the ways this
        // can fail are the ways the page itself can go away underneath one.
        catch (JSDisconnectedException) { }
        catch (ObjectDisposedException) { }
        catch (OperationCanceledException) { }
    }

    /// <summary>
    /// Walks the palette with the arrow keys. Only the focus moves - a swatch is picked by pressing it, the
    /// same way it is picked with the pointer - so arrowing across a palette does not fire a change for every
    /// color it passes over.
    /// </summary>
    private async Task HandleOnPresetsKeyDown(KeyboardEventArgs e, int index)
    {
        if (e.CtrlKey || e.AltKey || e.MetaKey) return;

        var count = _presetItems.Count;

        if (count == 0) return;

        // A palette laid out on a grid is walked as a grid; one left to wrap has no row length anything can
        // know, so the vertical keys move along it one swatch at a time like the horizontal ones do.
        var columns = PresetsPerRow > 0 ? Math.Min(PresetsPerRow.Value, count) : 1;
        // The direction the palette is laid out in, a page's or a content's included, read only for the keys
        // that act on it since one Dir does not name costs a round trip.
        var step = await IsRtlArrowAsync(_js, e.Key) ? -1 : 1;

        var target = e.Key switch
        {
            "ArrowRight" => index + step,
            "ArrowLeft" => index - step,
            "ArrowDown" => index + columns,
            "ArrowUp" => index - columns,
            "Home" => 0,
            "End" => count - 1,
            _ => index
        };

        if (target == index) return;

        // Clamped rather than wrapped: a palette is read as a picture of the colors on offer, and a focus
        // that jumps from the end of one row to the start of the next reads as having lost its place.
        target = Math.Clamp(target, 0, count - 1);

        _presetFocusIndex = target;

        StateHasChanged();

        await _presetRefs[target].FocusSafelyAsync();
    }

    private async Task HandleOnPresetClick(string preset)
    {
        if (_IsInteractive is false) return;

        // A preset that carries no alpha of its own keeps the alpha the picker is already on, so picking a
        // hue out of the palette does not undo the transparency that was dialled in.
        _color.Parse(preset, _color.A);

        await ChangeAsync(final: true);
    }

    private async Task HandleOnEyeDropperClick()
    {
        if (_IsInteractive is false) return;

        string? picked;

        try
        {
            picked = await _js.BitColorPickerOpenEyeDropper();
        }
        // The eyedropper is open for as long as the user takes to aim it, which is long enough for the page
        // to go away underneath it: the circuit drops, the interop is disposed, or the call is cancelled with
        // it. Whichever way it ends, there is no color to apply and nothing left to apply it to.
        catch (JSDisconnectedException)
        {
            return;
        }
        catch (ObjectDisposedException)
        {
            return;
        }
        catch (OperationCanceledException) // TaskCanceledException among them
        {
            return;
        }

        // Null means the user dismissed the eyedropper, which leaves the color where it was.
        if (picked.HasNoValue()) return;

        _color.Parse(picked, _color.A);

        await ChangeAsync(final: true);
    }

    /// <summary>
    /// Publishes the color the picker has just moved to: the bound parameters first, then the callbacks.
    /// </summary>
    /// <param name="final">Whether this is the end of a gesture rather than a step of one.</param>
    /// <param name="notifyChange">
    /// Whether OnColorChange should fire. The end of a drag has nothing new to report - the last move already
    /// reported it - so it only raises OnChangeEnd.
    /// </param>
    private async Task ChangeAsync(bool final = false, bool notifyChange = true)
    {
        var value = _color.ToString(_format);
        var alpha = _color.A;
        var previous = Value;

        var colorTaken = false;
        var alphaTaken = false;

        _publishing = true;

        try
        {
            // Read back rather than assumed: a consumer is free to answer with a different color - clamping
            // it to a palette, rounding it, refusing it - and it is that answer the next render brings back.
            colorTaken = await AssignValueAsync(value);
            if (colorTaken)
            {
                _colorParam = Value;
            }

            alphaTaken = await AssignAlpha(alpha);
            if (alphaTaken)
            {
                _alphaParam = Alpha;
            }
        }
        finally
        {
            _publishing = false;
        }

        // An answer that differs from what was published is a color pushed in by the consumer like any
        // other, and the picker follows it. It could not be followed as it arrived, since it arrived while
        // the publish was still half-applied, so it is followed here instead - once, off the values that
        // came back, rather than off every render that carried them.
        if (colorTaken && Value != value)
        {
            _color.Parse(Value, alphaTaken ? Alpha : _color.A);

            value = Value ?? _color.ToString(_format);
        }
        else if (alphaTaken && Alpha != alpha)
        {
            _color.A = Alpha;
        }

        // The form hears of the value only once it is the model's, and only when it actually moved: a step of a
        // drag that rounds to the same string has changed nothing a validator could read. Nor does it hear of a
        // value the picker only rewrote in another notation - a Format changed by the app - which nobody picked.
        if (value != previous)
        {
            if (colorTaken && (notifyChange || final))
            {
                NotifyFieldChanged();
            }

            if (notifyChange)
            {
                await OnChange.InvokeAsync(value);
            }
        }

        if (notifyChange || final)
        {
            var args = new BitColorChangeEventArgs
            {
                Color = value,
                Alpha = _color.A,
                Hex = _color.Hex,
                HexAlpha = _color.HexAlpha,
                Rgb = _color.Rgb,
                Rgba = _color.Rgba,
                Hsl = _color.Hsl,
                Hsv = _color.Hsv,
                Hwb = _color.Hwb,
                Oklch = _color.Oklch,
                ColorDescription = _color.ColorDescription
            };

            if (notifyChange)
            {
                await OnColorChange.InvokeAsync(args);
            }

            if (final)
            {
                await OnChangeEnd.InvokeAsync(args);
            }
        }

        StateHasChanged();
    }

    /// <summary>
    /// Writes a color the picker moved to into the Value, unless it is bound one way and so has nowhere to be
    /// written back to, and reports whether it was taken.
    /// </summary>
    private async Task<bool> AssignValueAsync(string value)
    {
        if (ValueHasBeenSet && ValueChanged.HasDelegate is false) return false;

        if (Value == value) return true;

        Value = value;

        await ValueChanged.InvokeAsync(value);

        return true;
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out string? result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        if (value.HasNoValue() || BitInternalColor.IsValid(value))
        {
            result = value;
            parsingErrorMessage = null;
            return true;
        }

        result = default;
        parsingErrorMessage = $"The {DisplayName ?? FieldIdentifier.FieldName} field is not a valid color.";
        return false;
    }

    /// <summary>
    /// Reads a number out of a DOM event. The browser always writes them in the invariant format, whatever
    /// the culture of the application, so that is how they are read back.
    /// </summary>
    private static bool TryReadNumber(object? value, out double number)
    {
        return double.TryParse(value as string, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
    }



    /// <summary>
    /// Drops the drag listeners the gradient was given. The element they were attached to is gone - hidden by
    /// <see cref="ShowSaturationArea"/>, or taken down with the whole picker - so what is left to release is
    /// the abort controller that holds them on the JavaScript side.
    /// </summary>
    /// <remarks>
    /// The JavaScript side owns the listeners, and they hold the .NET reference the moves are reported
    /// through, so it is told to drop them first. Whatever that call answers - a torn-down circuit, or a setup
    /// that never returned an id to release - the reference itself is released here, so it is never left
    /// registered, and the next registration starts from a new one.
    /// </remarks>
    private async Task ReleasePointerAsync()
    {
        var id = _abortControllerId;
        var dotnetObj = _dotnetObj;

        // Both cleared first, so a release that fails is not retried against a controller that is already gone.
        _abortControllerId = null;
        _dotnetObj = null;

        try
        {
            if (id.HasValue())
            {
                await _js.BitColorPickerDispose(id);
            }
        }
        catch (JSException) { } // whatever the interop answered, the listeners went with the element
        catch (JSDisconnectedException) { }
        catch (ObjectDisposedException) { }
        catch (OperationCanceledException) { }
        finally
        {
            dotnetObj?.Dispose();
        }
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        await ReleasePointerAsync();

        await base.DisposeAsync(disposing);
    }
}
