using System.Text;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The OTP input is used for MFA procedure of authenticating users by a one-time password.
/// </summary>
public partial class BitOtpInput : BitInputBase<string?>
{
    private int _length;
    private bool _isSetup;
    private bool _autoFocused;
    private bool _isTakingOverPrerendered;
    private bool _setupSmsAutoFill;
    private string? _statusMessage;
    private string _LabelId => field ??= $"BitOtpInput-{UniqueId}-label";
    private string? _lastFilledValue;
    private Regex? _patternRegex;
    private bool _wasInvalid;
    private bool _wasLoading;
    private string? _patternSource;
    private string _DescriptionId => field ??= $"BitOtpInput-{UniqueId}-description";
    private string _ErrorId => field ??= $"BitOtpInput-{UniqueId}-error";
    private string _ErrorLabelId => field ??= $"BitOtpInput-{UniqueId}-error-label";
    private string?[] _inputIds = [];
    // The names of the inputs, which only the length and the format of them change.
    private string? _ariaLabelsFormat;
    private string[] _ariaLabels = [];
    private string?[] _inputValues = [];
    private bool[] _inputFocusStates = [];
    private ElementReference[] _inputRefs = [];
    private DotNetObjectReference<BitOtpInput> _dotnetObj = default!;

    // The completed code that OnFill was raised for last, kept aside while the consumer has put another
    // value into the inputs. A consumer that hands the very same code back before the user has touched the
    // inputs (a parent re-rendered by an async ValueChanged with a value that is still behind, then with the
    // current one) is showing the code that was already reported, so the guard is closed over it again
    // rather than letting that code raise OnFill (and the AutoSubmit) a second time.
    private string? _displacedFilledValue;

    // The attempt OnFill was raised for last, told apart from the ones before it, and whether it is over: OnFill has
    // returned, and the form was submitted where the AutoSubmit asks for it.
    private int _fillAttempt;
    private bool _isFillAnswered;

    // The rules that decide which characters the code may hold. They are plain parameters, so they can
    // change at any time, and the characters that are already in the inputs have to follow them.
    private (bool Uppercase, bool Lowercase, bool NormalizeDigits, string? Pattern, BitInputType? Type) _restrictions;

    // The index whose clearing was already applied by the keydown handler (Delete). The input event
    // that the browser raises afterwards must not clear it a second time, otherwise it would undo the
    // auto shift that the keydown handler has already performed.
    private int _handledClearIndex = -1;

    // The index that the pending input event has to auto shift instead of simply clearing, set by the
    // keydown handler when Backspace is pressed while AutoShift is enabled.
    private int _pendingShiftIndex = -1;

    // The latest input event raised by each input, by the sequence number it was given. An input event waits a moment
    // before it reads what the browser did (see HandleOnInput), and nothing promises that two of them resume in the
    // order they were raised - a WebAssembly timer does not - so one that a later event of the same input has
    // overtaken steps aside rather than write the value it read over the newer one.
    private readonly Dictionary<int, int> _latestInputEvents = [];
    private int _inputEventSequence;

    // The input that the latest keydown typing a character was pressed in, until the input event of that key. It tells a
    // key typed behind the character of the last input (typing on past the end of the code) apart from a whole code
    // written over that character, which a code of two characters cannot be told apart from by its length.
    private int _typedKeyIndex = -1;

    // The keys an input holds behind its character, as the latest input event of that input reported them (keys typed
    // before the focus moved on, see HandleOnInput). A run that has grown by one more key is typed, never a whole code,
    // even once it is as long as the code.
    private (int Index, string Value)? _typedRun;

    // Set from a refused key until the focus is put back for it. On Blazor Server the script has moved the focus on by
    // the time the key is refused, so the keys typed before the answer gets there arrive from inputs further along than
    // they belong to: Cursor is the input the next of them goes to, Index the input the latest one was typed into and
    // Text what that input held then. A click on an input meanwhile starts it over there: Index and Cursor are the input
    // clicked, and Text is null until a key is typed into it.
    private (int Index, string? Text, int Cursor)? _keysAfterRefusal;

    // How many input events in a row the same input has raised since the focus was last put on it, which tells the script
    // the key an answer is for (see BitOtpInput.ts focusAfterInput).
    private (int Index, int Count) _keysInInput;

    // How many clicks on the inputs the script has told of, which tells it the clicks made since a key it is answered.
    private int _clicks;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Provides the cascading parameters of the BitOtpInput component, supplied by a <see cref="BitParams"/>
    /// ancestor. Each of them is a default rather than an override: a component that writes a parameter for
    /// itself keeps its own value, and only what it left unset is filled in from here.
    /// </summary>
    /// <remarks>
    /// The intended use is to allow shared configuration or settings to be applied to multiple otp input components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitOtpInputParams.ParamName)]
    public BitOtpInputParams? CascadingParameters { get; set; }



    /// <summary>
    /// The accent color of the inputs, applied to the border and the focus ring of the focused input.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over <c>--bit-OtpInput-focus-border-color</c>, <c>--bit-OtpInput-focus-color</c> and
    /// <c>--bit-OtpInput-loader-color</c>; left unset, the accent is primary unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Accent { get; set; }

    /// <summary>
    /// If true, the first input is auto focused.
    /// </summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Enables auto shifting the indexes while clearing the inputs using Delete or Backspace.
    /// </summary>
    [Parameter] public bool AutoShift { get; set; }

    /// <summary>
    /// Submits the form the component sits in (a plain form or an EditForm) as soon as the code is complete,
    /// right after the <see cref="OnFill"/>, the way pressing Enter would: the form still validates before it
    /// is submitted, and nothing happens outside of a form.
    /// </summary>
    [Parameter] public bool AutoSubmit { get; set; }

    /// <summary>
    /// Removes the focus from the inputs as soon as the code is complete, which is what dismisses the
    /// virtual keyboard of a phone once there is nothing left to type.
    /// </summary>
    [Parameter] public bool BlurOnFill { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitOtpInput.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitOtpInputClassStyles? Classes { get; set; }

    /// <summary>
    /// The description (helper text) rendered under the inputs, which the group of the inputs references
    /// through its aria-describedby so that screen readers announce it along with the name of the group.
    /// It is where the sentence that turns a row of empty boxes into a question the user can answer
    /// belongs: where the code was sent, how long it is good for, or what a server that rejected it said.
    /// While <see cref="Invalid"/> or <see cref="Loading"/> is on it also sits in the live region of the
    /// component, so the wait for the answer and a rejection are announced at the moment they happen rather
    /// than waiting for the focus to come back to the code.
    /// </summary>
    [Parameter] public string? Description { get; set; }

    /// <summary>
    /// Custom template for the description (helper text) rendered under the inputs, which takes precedence
    /// over the <see cref="Description"/>. It is referenced the very same way, so a "resend the code"
    /// button or a countdown put in here is announced with the group as well.
    /// </summary>
    [Parameter] public RenderFragment? DescriptionTemplate { get; set; }

    /// <summary>
    /// The message shown under the inputs when the app itself rejected the code (a server that refused it, a rule
    /// spanning two fields). Setting it marks the code invalid on its own - the same look and the same aria-invalid
    /// attribute <see cref="Invalid"/> gives it - and the message is referenced by the group of the inputs through
    /// aria-describedby and announced by a live region the moment it shows up.
    /// </summary>
    /// <remarks>
    /// A code inside an <c>EditForm</c> already gets its messages from the cascading EditContext, which
    /// <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it is set - or
    /// the <c>ValidationMessage</c> component shows wherever the page puts it. While it is shown the
    /// <see cref="Description"/> reads as the hint it is again, rather than as the reason of the rejection, and the
    /// live region says this message instead of it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the code the moment the rejection
    /// shows up - in place of the default "Invalid input" for a template, and only when it is set for the forced
    /// state, whose reason is usually explained (and announced) elsewhere - and the group of the inputs references it
    /// through aria-describedby, so the same reason is read out on every later focus too. A plain
    /// <see cref="ErrorMessage"/> is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a template
    /// switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// The custom content of the error message, which replaces the plain <see cref="ErrorMessage"/> text and marks
    /// the code invalid in the same way. It replaces the message for a screen reader as well: a template is free to
    /// render anything at all, so the live region announces <see cref="ErrorMessageAriaLabel"/> for it, or a bare
    /// "Invalid input" when that is not set.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// Stretches the row of inputs across the width it is given and lets the inputs share it evenly, instead
    /// of drawing them at the fixed width of their <see cref="Size"/>. It is what keeps a long code from
    /// running off the side of a narrow screen, and what lines a code entry up with the full width fields
    /// above and below it on a sign-in form. Only the axis the code is laid out on is affected: the height
    /// of the inputs stays the one of the size class, and a <see cref="Vertical"/> row stretches its inputs
    /// across the column instead of stacking more of them.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The composite format of the aria-label rendered on each input, where {0} is the one based index
    /// of the input and {1} is the <see cref="Length"/>. Set it to localize the position that screen
    /// readers announce for each input. The default is "{0} of {1}".
    /// </summary>
    [Parameter] public string? InputAriaLabelFormat { get; set; }

    /// <summary>
    /// Sets the inputmode html attribute of the inputs, which is what decides the virtual keyboard that a
    /// phone brings up without changing the element that is rendered. It defaults to the keyboard that
    /// matches the <see cref="Type"/>, so it is only needed to ask for a keyboard the type does not imply,
    /// like the telephone keypad (whose keys are larger than the numeric ones on most Android keyboards)
    /// for a code of digits.
    /// </summary>
    [Parameter] public BitInputMode? InputMode { get; set; }

    /// <summary>
    /// Paints the inputs with the error state without an EditContext taking part in it, which is what
    /// reports a code that the server has rejected ("that code is not correct, try again"): the failure
    /// only becomes known once the code has been submitted, so there is nothing for a validator to see.
    /// It also marks the inputs with aria-invalid, puts the <see cref="Description"/> (or the
    /// <see cref="ErrorMessageAriaLabel"/>, when there is one) into the live region of the component so that the
    /// rejection is announced at the moment it arrives rather than when the focus comes back to the code, and a
    /// failing validation of an EditContext still shows the very same state on its own. An
    /// <see cref="ErrorMessage"/> says why the code was rejected under the inputs, and implies this state.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// Label displayed above the inputs.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// Custom template for the label displayed above the inputs.
    /// </summary>
    [Parameter] public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// Length of the OTP or number of the inputs.
    /// </summary>
    [Parameter] public int Length { get; set; } = 5;

    /// <summary>
    /// Puts the component into the busy state of a code that has been submitted and is being checked, which
    /// is the step between the <see cref="OnFill"/> and the answer that either lets the user through or sets
    /// the <see cref="Invalid"/>. It paints an indeterminate progress bar under the inputs, marks the group
    /// with aria-busy so that the changes inside it are not announced one by one while the code is being
    /// checked, puts the <see cref="Description"/> into the live region of the component so that the wait
    /// itself is announced rather than only drawn, and holds the code still the way the
    /// <see cref="BitInputBase{TValue}.ReadOnly"/> does, so that nothing can be typed over a code whose
    /// answer is already on its way.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Loading { get; set; }

    /// <summary>
    /// Turns every character of the code into its lower case form as it is typed or pasted, the mirror of
    /// the <see cref="Uppercase"/> and applied under the very same rules: before the <see cref="Pattern"/>
    /// is applied, so an expression restricted to lower case letters accepts an upper case keystroke, and
    /// to a code that is assigned to the component as much as to one that is typed into it. The
    /// <see cref="Uppercase"/> wins when both are set.
    /// </summary>
    [Parameter] public bool Lowercase { get; set; }

    /// <summary>
    /// The text rendered in place of every filled input, which hides the code without turning the inputs
    /// into password inputs, so a masking character of its own (a bullet, an asterisk, an emoji) can be
    /// used. The value of the component stays the code that was typed.
    /// </summary>
    [Parameter] public string? Mask { get; set; }

    /// <summary>
    /// Glues the inputs of each group together into a single field instead of leaving them standing next to
    /// each other: the gaps between them are closed, the rule they share is drawn once, and only the two
    /// ends of every group keep their rounding, which is the look of a code printed in a single box. The
    /// groups are the ones the <see cref="Separator"/> makes, so a separator with a
    /// <see cref="SeparatorInterval"/> of 3 renders a six character code as two joined boxes of three.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Merged { get; set; }

    /// <summary>
    /// Turns the digits of the other numbering systems (the Persian ۰۱۲۳, the Arabic-Indic ٠١٢٣, the
    /// full width ０１２３ and the rest) into their ASCII form as they are typed or pasted, which is what
    /// lets a code that arrives in a message written in the language of the user be typed on the keyboard
    /// of that language rather than being rejected as if it were not a number at all. The conversion
    /// happens before the <see cref="Pattern"/> is applied and before the <see cref="Type"/> rejects what
    /// is not a digit, and the value of the component is the ASCII form that a server expects.
    /// </summary>
    [Parameter] public bool NormalizeDigits { get; set; }

    /// <summary>
    /// Disables both the SMS auto fill of the OTP through the WebOTP API of the browser and the
    /// one-time-code autofill of the inputs themselves.
    /// </summary>
    [Parameter] public bool NoSmsAutoFill { get; set; }

    /// <summary>
    /// Callback for when all of the inputs are filled.
    /// </summary>
    [Parameter] public EventCallback<string?> OnFill { get; set; }

    /// <summary>
    /// onfocusin event callback for each input.
    /// </summary>
    [Parameter] public EventCallback<(FocusEventArgs Event, int Index)> OnFocusIn { get; set; }

    /// <summary>
    /// onfocusout event callback for each input.
    /// </summary>
    [Parameter] public EventCallback<(FocusEventArgs Event, int Index)> OnFocusOut { get; set; }

    /// <summary>
    /// oninput event callback for each input.
    /// </summary>
    [Parameter] public EventCallback<(ChangeEventArgs Event, int Index)> OnInput { get; set; }

    /// <summary>
    /// Callback for when what was typed, pasted or auto filled is rejected in full by the
    /// <see cref="Type"/> or the <see cref="Pattern"/>, so that nothing of it reaches the inputs. It
    /// receives the rejected text along with the index of the input that received it, and it is what
    /// turns a silent rejection into a visible one, a message or a shake of the row. A paste that only
    /// loses some of its characters, like a code copied with the dashes in it, is not a rejection and
    /// does not raise it.
    /// </summary>
    [Parameter] public EventCallback<(string Value, int Index)> OnInvalid { get; set; }

    /// <summary>
    /// onkeydown event callback for each input.
    /// </summary>
    [Parameter] public EventCallback<(KeyboardEventArgs Event, int Index)> OnKeyDown { get; set; }

    /// <summary>
    /// onpaste event callback for each input.
    /// </summary>
    [Parameter] public EventCallback<(ClipboardEventArgs Event, int Index)> OnPaste { get; set; }

    /// <summary>
    /// A function applied to a chunk of characters that reaches the component in one go (a paste, an SMS
    /// auto fill, or a multi character input event) before anything else is done with it, which is what
    /// pulls the code out of the text it was copied inside of. The per character filtering of the
    /// <see cref="Type"/> and the <see cref="Pattern"/> cannot do that on its own for a code of letters,
    /// since the letters of the words around it match just as well as the ones of the code:
    /// "your code is A1B2C3" would fill the inputs with "YOURCODEI". Returning an empty string rejects the
    /// chunk, which raises <see cref="OnInvalid"/>. It is not applied to a single typed character, and an
    /// exception thrown out of it leaves the chunk untouched rather than breaking the input.
    /// </summary>
    [Parameter] public Func<string, string>? PasteTransformer { get; set; }

    /// <summary>
    /// A regular expression that every single character of the code has to match, which is what narrows
    /// the code down to a set of characters that no input type covers on its own, like upper case
    /// letters or hexadecimal digits. Characters that do not match are rejected while typing and
    /// dropped while pasting. An unusable expression is ignored rather than breaking the input.
    /// </summary>
    [Parameter] public string? Pattern { get; set; }

    /// <summary>
    /// The hint text rendered in the empty inputs. A string as long as the <see cref="Length"/> is
    /// spread over the inputs one character each, any other value is rendered in every input as is.
    /// </summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>
    /// Defines whether to render inputs in the opposite direction.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Reversed { get; set; }

    /// <summary>
    /// The text rendered between the inputs, like a dash or a dot, to make a long code easier to read.
    /// </summary>
    [Parameter] public string? Separator { get; set; }

    /// <summary>
    /// The number of inputs of each group that the <see cref="Separator"/> is rendered between, which is
    /// how a long code is split into the chunks it is usually printed in, like 123-456. The default is 1,
    /// meaning a separator between every pair of inputs. Values below 1 are treated as 1.
    /// </summary>
    [Parameter] public int SeparatorInterval { get; set; } = 1;

    /// <summary>
    /// Custom template rendered between the inputs in place of the <see cref="Separator"/> text, which is
    /// what puts an icon or any other markup between the groups of a code. The context is the zero based
    /// index of the input the separator is rendered before, so a template can tell one separator of the
    /// row from another. It takes precedence over the <see cref="Separator"/>.
    /// </summary>
    [Parameter] public RenderFragment<int>? SeparatorTemplate { get; set; }

    /// <summary>
    /// Keeps the code free of holes: giving the focus to an input that sits after the first empty one, by
    /// clicking it or with an arrow key, moves the focus to that first empty input instead, and a chunk of
    /// characters that arrives at once (a paste or an auto fill) cannot land past it either, so the code is
    /// always filled from its start onwards. Without it a character typed into the middle of an empty row
    /// is reported as if it were the first one of the code, since the value is the characters of the inputs
    /// joined together and an empty input contributes nothing to it. A complete code is left alone, so any
    /// of its characters can still be clicked and corrected.
    /// </summary>
    [Parameter] public bool Sequential { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations or
    /// those of any other validator of the form - under the inputs, where <see cref="ErrorMessage"/> goes, so an
    /// <c>EditForm</c> needs no <c>ValidationMessage</c> component beside the code. The group of the inputs
    /// references them through aria-describedby, so they are read out whenever the code is entered.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it
    /// is set. Unlike an ErrorMessage, the messages are not announced through the live region: a submit validates
    /// every field of the form at once, and a message from each of them read out in a row would bury the form under
    /// its own errors - the field that takes the focus says what is wrong with it. A code that validates nothing
    /// (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// Turns the whole component into a single stop of the tab order: only the first input is reachable
    /// with the Tab key and the rest are left to the auto advancing focus, the arrow keys and the mouse.
    /// Tabbing out of the code then lands on the element after it rather than on its next character,
    /// which is what a group of inputs that hold one single value is expected to do.
    /// </summary>
    [Parameter] public bool SingleTabStop { get; set; }

    /// <summary>
    /// The size of the inputs.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-OtpInput-*</c> size variables (the box size, width and height, the font
    /// size and the description font size); left unset, the boxes are medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitOtpInput.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitOtpInputClassStyles? Styles { get; set; }

    /// <summary>
    /// Type of the inputs.
    /// </summary>
    [Parameter] public BitInputType? Type { get; set; }

    /// <summary>
    /// Turns every character of the code into its upper case form as it is typed or pasted, which is what
    /// lets a code that is printed in upper case be typed in either case. The conversion happens before
    /// the <see cref="Pattern"/> is applied, so an expression restricted to upper case letters accepts a
    /// lower case keystroke instead of rejecting it.
    /// </summary>
    [Parameter] public bool Uppercase { get; set; }

    /// <summary>
    /// The visual variant of the inputs, which decides how much of the frame around each input is
    /// painted: a full fill, only an outline, or just an underline.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitVariant? Variant { get; set; }

    /// <summary>
    /// Defines whether to render inputs vertically.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Vertical { get; set; }



    /// <summary>
    /// The ElementReferences to the input elements of the BitOtpInput.
    /// </summary>
    public ElementReference[] InputElements => _inputRefs;

    /// <summary>
    /// Removes the focus from the input of the BitOtpInput that currently holds it, which is what dismisses
    /// the virtual keyboard of a phone once there is nothing left to type. Nothing happens when the focus
    /// is somewhere else on the page, so a component that filled itself in the background never takes it
    /// away from what the user is doing.
    /// </summary>
    public async ValueTask BlurAsync()
    {
        // The javascript side resolves the focused element from the root, which is only bound once the
        // component has been rendered.
        if (IsRendered is false) return;

        try
        {
            await _js.BitOtpInputBlur(RootElement);
        }
        catch (JSDisconnectedException) { } // the circuit may already be gone at this point.
    }

    /// <summary>
    /// Clears the value of all of the inputs of the BitOtpInput. It does nothing while the component is
    /// disabled or read-only, and it is deliberately not refused by the <see cref="Loading"/>: that state
    /// belongs to the consumer calling this, whose answer from the server is usually what clears the code.
    /// </summary>
    public async Task Clear()
    {
        if (Disabled || ReadOnly || InvalidValueBinding()) return;

        // A Backspace or a Delete that is still waiting for the input event the browser raises after it
        // would otherwise write its result over the cleared inputs.
        _handledClearIndex = -1;
        _pendingShiftIndex = -1;
        _keysAfterRefusal = null;

        Array.Clear(_inputValues);

        CurrentValueAsString = string.Empty;

        await CallOnFill();

        StateHasChanged();
    }

    /// <summary>
    /// Gives focus to a specific input element of the BitOtpInput.
    /// The index is clamped into the range of the rendered inputs.
    /// </summary>
    public ValueTask FocusAsync(int index = 0)
    {
        // The element references are only bound once the inputs have been rendered, so calling this from
        // an initializing consumer would ask the browser to focus an element that is not there yet.
        if (IsRendered is false || _inputRefs.Length == 0) return ValueTask.CompletedTask;

        return _inputRefs[Math.Clamp(index, 0, _inputRefs.Length - 1)].FocusAsync();
    }

    /// <summary>
    /// Gives focus to the input holding the first character of the code.
    /// </summary>
    /// <remarks>
    /// The inherited overloads are overridden rather than left alone because an argument list of none is
    /// resolved to the parameterless one of the base class rather than to the <see cref="FocusAsync(int)"/>
    /// above, which would leave the plainest call of the four the only one that is not refused before the
    /// first render - the element references of an OTP input are bound once its inputs have been rendered,
    /// and the inherited overload would ask the browser for an element that is not there yet.
    /// </remarks>
    public override ValueTask FocusAsync() => FocusAsync(0);

    /// <inheritdoc cref="FocusAsync()" path="/summary"/>
    /// <param name="preventScroll">A Boolean value indicating whether or not the browser should scroll
    /// the document to bring the newly-focused element into view.</param>
    /// <inheritdoc cref="FocusAsync()" path="/remarks"/>
    public override ValueTask FocusAsync(bool preventScroll)
    {
        if (IsRendered is false || _inputRefs.Length == 0) return ValueTask.CompletedTask;

        return _inputRefs[0].FocusAsync(preventScroll);
    }



    [JSInvokable("SetValue")]
    public async Task _SetValue(string value, int index)
    {
        if (IsDisposing) return;

        if (Disabled || IsReadOnly || InvalidValueBinding()) return;
        if (value.HasNoValue()) return;

        var sanitized = SanitizeValue(TransformPastedValue(value));
        if (sanitized.HasNoValue())
        {
            await OnInvalid.InvokeAsync((value, Math.Clamp(index, 0, _length - 1)));
            return;
        }

        _keysAfterRefusal = null;

        var startIndex = GetChunkStartIndex(sanitized.Length, index);

        SetInputsValue(sanitized, startIndex, clearRest: false);

        CurrentValueAsString = string.Join(string.Empty, _inputValues);

        await FocusFirstEmptyInput(startIndex);

        if (IsDisposing) return;

        await CallOnFill();

        if (IsDisposing) return;

        // Unlike an event callback, a JSInvokable method does not re-render the component on its own,
        // so an uncontrolled component would keep showing the inputs it had before the paste.
        StateHasChanged();
    }

    [JSInvokable("ClearValue")]
    public async Task _ClearValue()
    {
        if (IsDisposing) return;

        // Unlike the Clear of the consumer, a cut is the user editing the code, so it is refused by the
        // states that refuse a keystroke as well.
        if (Disabled || IsReadOnly) return;

        // A cut is a copy that takes the code with it, and the javascript side has already put the whole
        // code on the clipboard by the time this is called, so all that is left of it is the clearing.
        await Clear();

        if (IsDisposing) return;

        // The whole code was taken out of the inputs at once, wherever the caret happened to be, so the
        // typing carries on at the start of an empty code rather than in the middle of one.
        await FocusAsync();
    }

    [JSInvokable("ClickInput")]
    public void _ClickInput(int index, int clicks)
    {
        if (IsDisposing) return;

        _clicks = clicks;

        // A Sequential code takes the typing back to its first empty input whichever input after it is clicked.
        if (Sequential && Array.FindIndex(_inputValues, v => v.HasNoValue()) is var emptyIndex && emptyIndex >= 0 && emptyIndex < index) return;

        // The keys typed from here on belong to the input the user picked, not to where a refused key before it leads. The
        // render answering that key may still write over them in the browser, though, so they are answered like the ones after
        // a refusal, which has the script show them again.
        if (_keysAfterRefusal is not null)
        {
            _keysAfterRefusal = (index, null, index);
        }
    }



    protected override string RootElementClass => "bit-otp";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Variant switch
        {
            BitVariant.Fill => "bit-otp-fil",
            BitVariant.Outline => "bit-otp-otl",
            BitVariant.Text => "bit-otp-txt",
            _ => "bit-otp-otl"
        });

        // Accent and Size publish nothing while they are unset, which is what lets the stylesheet tell a default from a
        // choice: the public --bit-OtpInput-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Accent, "bit-otp"));

        parts.Add(Reversed, "bit-otp-rvs");

        parts.Add(Merged, "bit-otp-mrg");

        parts.Add(IsReadOnly, "bit-otp-rdl");

        parts.Add(Loading, "bit-otp-ldg");

        parts.Add(Disabled is false && Required, "bit-otp-req");

        parts.Add(BitCssClasses.Size(Size, "bit-otp"));

        parts.Add(Vertical, "bit-otp-vrt");

        parts.Add(FullWidth, "bit-otp-fwi");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        ResizeInputs();

        SetDefaultValue();

        InitializePrerenderedText(_js);

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        // Applied before anything below reads a parameter, so that the Length, the restrictions and the
        // value all follow what the cascade filled in rather than what the component was left with.
        CascadingParameters?.UpdateParameters(this);

        // The Length is a plain parameter, so it can change at any time. Everything that is sized by it
        // has to follow, otherwise the render loop below would index past the end of these arrays.
        if (_length != NormalizedLength)
        {
            ResizeInputs();
        }

        // The focus is only followed while something is painted from it, so what was recorded before is stale by the
        // time a Focused class or style comes back.
        if (HasFocusedStyling is false) Array.Clear(_inputFocusStates);

        // The sentence that goes with the two states the component paints for a code that has left the
        // page - the wait of a code being checked and the rejection that may come back - put into the live
        // region while either of them is on and taken back out of it as they are cleared, so that the very
        // same description is announced again when the next attempt is rejected too, and a second attempt
        // rejected with another sentence is announced with that one. The busy state needs it as much as the
        // error one does: aria-busy asks a screen reader to hold off on the changes inside the group, it
        // never announces the wait itself. Assigning the text it already holds changes nothing in the DOM
        // and is therefore not announced, which is what keeps a state that merely re-renders quiet. A
        // DescriptionTemplate is markup rather than text, so there is nothing to copy into the region and
        // the consumer keeps the announcement of it.
        // An error message of the app's own is the reason itself, so it is what the region says of a rejection; the
        // Description still carries the wait, and the reason of a code only marked Invalid.
        var description = DescriptionTemplate is null ? Description : null;
        _statusMessage = Loading ? description : LiveErrorText ?? (Invalid ? description : null);

        // Narrowing the set of characters that the code may hold has to reach the characters that are
        // already in the inputs too, otherwise the component would keep showing (and reporting) a code
        // that it would now reject, and widening it has to give a code that was cut down on its way in a
        // chance to be applied again.
        var restrictions = (Uppercase, Lowercase, NormalizeDigits, Pattern, Type);
        var restrictionsChanged = _restrictions != restrictions;
        _restrictions = restrictions;

        // A null CurrentValue is a request to clear the inputs, which is why it is compared as an empty
        // string here instead of being skipped like it used to be.
        if (restrictionsChanged || (CurrentValue ?? string.Empty) != string.Join(string.Empty, _inputValues))
        {
            SetInputsValue(CurrentValue);

            var appliedValue = string.Join(string.Empty, _inputValues);

            // What ends up in the inputs is not always what was assigned: a code longer than the inputs
            // can hold loses its extra characters, the Uppercase turns it into its upper case form and
            // the Pattern along with the Type drop the characters they reject. Reporting a value that the
            // component is not showing would leave the two out of sync for good, so the value follows
            // what ended up in the inputs rather than the other way around.
            if ((CurrentValue ?? string.Empty) != appliedValue)
            {
                CurrentValueAsString = appliedValue;
            }

            UpdateFillGuardForAppliedValue(appliedValue);
        }

        // The answer to a submitted code has arrived once the busy state is turned off or the rejection is
        // turned on, and either way the code still in the inputs is the one to try again: the consumer often
        // leaves it there for the user to correct or to retry, so entering it once more - retyping its last
        // character, pasting it again - has to raise OnFill again rather than being swallowed by the guard.
        // A rejection that was on already changes nothing here, so CallOnFill asks for that one itself.
        if ((_wasLoading && Loading is false) || (_wasInvalid is false && HasError))
        {
            _lastFilledValue = null;
            _displacedFilledValue = null;
        }

        _wasLoading = Loading;
        _wasInvalid = HasError;

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            _dotnetObj = DotNetObjectReference.Create(this);
        }

        // The base class carries a single InputElement along with the FocusAsync overloads that address
        // it, and an OTP input has one element per character rather than one altogether. The input holding
        // the first character of the code stands in for it, so that the inherited members keep working
        // instead of running against an element reference that was never bound. It is re-bound on every
        // render because a Length that changes replaces the whole array of references.
        if (_inputRefs.Length > 0)
        {
            InputElement = _inputRefs[0];
        }

        if (firstRender)
        {
            _isTakingOverPrerendered = true;

            // The user is typing somewhere else on the page already, which is where the focus stays.
            if (await TakeOverPrerenderedText(_js)) _autoFocused = true;

            _isTakingOverPrerendered = false;
        }

        // A disabled input cannot take the focus, so a component that starts out disabled is focused on
        // the first render that finds it enabled rather than losing the auto focus altogether.
        if (Disabled is false && AutoFocus && _autoFocused is false && _isTakingOverPrerendered is false)
        {
            _autoFocused = true;

            // The first input left to fill rather than the first input of the row, so that a component
            // seeded with a partial code puts the caret where the typing is meant to carry on. A complete
            // code has none, in which case the first input is the one to land on.
            var emptyIndex = Array.FindIndex(_inputValues, v => v.HasNoValue());

            await _inputRefs[emptyIndex < 0 ? 0 : emptyIndex].FocusSafelyAsync();
        }

        // A read-only or a disabled component is showing a code rather than waiting for one, so it must
        // not ask the browser for the code that arrives by SMS, and one that is turned off while the
        // request is pending has to drop it rather than leaving the permission prompt of the browser up
        // over a component that would refuse the code anyway.
        var smsAutoFill = NoSmsAutoFill is false && IsReadOnly is false && Disabled is false;

        // The javascript side listens on the root element and resolves the input from the event target, so
        // it does not care how many inputs there are and only has to be set up again when the SMS request
        // itself has to be made or dropped. Repeating it for a Length that changed would tear the pending
        // WebOTP request down and ask for it again, which is what puts the permission prompt of the
        // browser back up over a component the user is already typing in.
        if (_isSetup && _setupSmsAutoFill == smsAutoFill) return;

        _isSetup = true;
        _setupSmsAutoFill = smsAutoFill;

        if (IsDisposed) return;

        try
        {
            await _js.BitOtpInputSetup(UniqueId, _dotnetObj, RootElement, smsAutoFill);
        }
        catch (JSDisconnectedException) { } // the circuit may already be gone at this point.
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out string? result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        result = value;
        parsingErrorMessage = null;
        return true;
    }



    // Whether the app shows a message of its own, which is one half of what the error line is rendered for.
    private bool HasErrorMessage => ErrorMessageTemplate is not null || ErrorMessage.HasValue();

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app
    // has no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? ShownValidationMessage => ShowValidationMessage && HasErrorMessage is false ? FieldValidationMessage : null;

    // Whether the error line is rendered, for the app's own message or for the EditContext's.
    private bool HasErrorLine => HasErrorMessage || ShownValidationMessage is not null;

    // A rejection the app decided on its own, which the EditContext knows nothing about. A message is one: a field
    // that says what is wrong with its value is a field saying the value is wrong.
    protected override bool HasError => Invalid || HasErrorMessage;

    // Whether ErrorMessageAriaLabel speaks for the rejection on screen: a template, which wins over a plain message
    // (see the markup) and is free to render anything at all, or the forced state without a message. A whitespace
    // label is no label - announcing it would leave the field sounding accepted.
    private bool HasErrorAriaLabel => ErrorMessageAriaLabel.HasValue()
                                      && (ErrorMessageTemplate is not null || (Invalid && ErrorMessage.HasNoValue()));

    // What the live region says of the rejection, always matching what is on screen: a plain message is its own text,
    // while a template has none on this side of the DOM, so it is announced as "Invalid input" rather than left in
    // silence. The forced state is the one rejection only announced with a label of its own, its reason being
    // explained - and announced - elsewhere.
    private string? LiveErrorText => HasErrorAriaLabel ? ErrorMessageAriaLabel
                                     : ErrorMessageTemplate is not null ? BitStrings.Current.InvalidInput
                                     : ErrorMessage.HasValue() ? ErrorMessage
                                     : null;

    // The id of what says why the value is wrong, for the aria-describedby. A label stands in for a template, which
    // may well be a bare icon with no text to describe the field with at all; the label of the forced state gives way
    // to a message of the EditContext on screen, which is the text the reader can see.
    private string? ErrorDescriptionId => HasErrorAriaLabel && (HasErrorMessage || ShownValidationMessage is null) ? _ErrorLabelId
                                          : HasErrorLine ? _ErrorId
                                          : null;

    private int NormalizedLength => Math.Max(1, Length);

    // The code is held still by the read-only state that the consumer asked for and by the busy state of a
    // code that has already been submitted alike, so everything the user could edit it with consults the
    // two together. The programmatic API is deliberately left out of it: the busy state belongs to the
    // consumer, so a Clear of its own must not be refused by the very state it has just switched on.
    private bool IsReadOnly => ReadOnly || Loading;

    private bool HasFocusedStyling => Classes?.Focused is not null || Styles?.Focused is not null;

    // The Length is a plain parameter, so a component that shrank between the render that laid the inputs
    // out and the event that one of them raises leaves that event addressing an input which is no longer
    // part of it, and every array of the component is sized by the Length.
    private bool IsStaleIndex(int index) => index < 0 || index >= _inputValues.Length;

    private bool HasSeparator => SeparatorTemplate is not null || Separator.HasValue();

    private int NormalizedSeparatorInterval => Math.Max(1, SeparatorInterval);

    // The groups that the separators cut the row of inputs into, which is what the merged layout glues
    // together: an input opens a group when it is the first of the row or the first after a separator, and
    // it closes one when it is the last of the row or the last before a separator. A group of a single
    // input opens and closes at once, which is what keeps all of its corners rounded.
    private bool IsGroupStart(int index) => index == 0 || (HasSeparator && index % NormalizedSeparatorInterval == 0);

    private bool IsGroupEnd(int index) => index == _length - 1 || (HasSeparator && (index + 1) % NormalizedSeparatorInterval == 0);

    // The characters of a code that is not shown must not reach the clipboard either, the very same way a
    // password input refuses to be copied, so the javascript side is told to leave the copy alone.
    private bool IsCodeHidden => Mask.HasValue() || Type is BitInputType.Password;

    private void ResizeInputs()
    {
        var oldValues = _inputValues;
        var oldFocusStates = _inputFocusStates;

        _length = NormalizedLength;
        _keysAfterRefusal = null;

        // A code of another length is another code, so the completed one that OnFill was raised for last
        // must not keep the callback from firing for the code that fills the resized component.
        _lastFilledValue = null;
        _displacedFilledValue = null;

        _inputIds =Enumerable.Range(0, _length).Select(i => $"BitOtpInput-{UniqueId}-input-{i}").ToArray();
        _inputRefs = new ElementReference[_length];
        _inputValues = new string?[_length];
        _inputFocusStates = new bool[_length];

        // Growing or shrinking the component keeps whatever the user has already typed in the inputs that
        // survive the resize, along with the focus state of the one they are typing in: no focusout is
        // raised for the inputs that the resize removes, so a lost focus state would never be restored.
        for (int i = 0; i < Math.Min(oldValues.Length, _length); i++)
        {
            _inputValues[i] = oldValues[i];
            _inputFocusStates[i] = oldFocusStates[i];
        }
    }

    // Only the types whose native element can actually hold a single character are rendered as they are.
    // A number typed input is the wrong element for a single character box: it reports an empty value for
    // the characters a number accepts but a code does not (e, +, -, .), it carries spin buttons, and the
    // mouse wheel changes it. The email and the url typed ones carry a constraint validation that a single
    // character can never satisfy, which would leave every box permanently invalid and keep a plain html
    // form from ever submitting. All three are rendered as text inputs instead: the keyboard they were
    // picked for comes from the inputmode below and the characters are enforced by IsAllowedChar, so
    // nothing of what the type was asked for is lost.
    private string GetInputType() => Type switch
    {
        BitInputType.Text => "text",
        BitInputType.Number => "text",
        BitInputType.Password => "password",
        BitInputType.Email => "text",
        BitInputType.Tel => "tel",
        BitInputType.Url => "text",
        _ => "text"
    };

    // The inputmode is what decides the virtual keyboard on a phone, which is where a one-time code is
    // typed most of the time, so every type maps to the keyboard that matches it, unless the InputMode
    // asks for another one.
    private string GetInputMode() => InputMode.ToHtmlValue() ?? Type switch
    {
        BitInputType.Number => "numeric",
        BitInputType.Email => "email",
        BitInputType.Tel => "tel",
        BitInputType.Url => "url",
        _ => "text"
    };

    // What the input shows, which is the masking text rather than the character itself while a Mask is
    // set. The value of the component is unaffected: only the rendering of the inputs is.
    private string? GetInputValue(int index)
    {
        var value = _inputValues[index];

        return (Mask.HasValue() && value.HasValue()) ? Mask : value;
    }

    private string? GetPlaceholder(int index)
    {
        if (Placeholder.HasNoValue()) return null;

        return Placeholder!.Length == _length ? Placeholder[index].ToString() : Placeholder;
    }

    // The aria-invalid that the base class manages for a failing validation travels in the
    // InputHtmlAttributes, which are splatted before this attribute is rendered, so the value that would
    // have been splatted has to be carried over here rather than being dropped.
    private string? GetAriaInvalid()
    {
        if (IsInvalid) return "true";

        return GetSplattedInputAttribute("aria-invalid");
    }

    // The tab order of a group of inputs holding a single value is decided by two things at once: the
    // SingleTabStop, which takes every input but the first one out of it, and the TabIndex of the
    // consumer, which places the component itself in an order of its own. The first one wins for the
    // inputs it removes, since a removed input has no position to be placed at, and the second one is
    // applied to the inputs that are still reachable.
    private string? GetTabIndex(int index)
    {
        if (SingleTabStop && index > 0) return "-1";

        return TabIndex;
    }

    private string[] GetInputAriaLabels()
    {
        var format = InputAriaLabelFormat.HasValue() ? InputAriaLabelFormat! : "{0} of {1}";

        if (_ariaLabels.Length == _length && _ariaLabelsFormat == format) return _ariaLabels;

        _ariaLabelsFormat = format;
        _ariaLabels = new string[_length];

        for (var index = 0; index < _length; index++)
        {
            // Formatted by hand rather than with string.Format so that a consumer supplied format can never
            // throw in the middle of a render.
            _ariaLabels[index] = format.Replace("{0}", (index + 1).ToString(), StringComparison.Ordinal)
                                       .Replace("{1}", _length.ToString(), StringComparison.Ordinal);
        }

        return _ariaLabels;
    }

    private string? GetInputStyles(int index)
    {
        // The inputs are re-rendered on every keystroke and there is one of these per input, so the
        // common case of a component without custom styles does not build a string at all.
        if (Styles is null) return null;

        StringBuilder cssStyles = new();

        if (Styles.Input is not null)
        {
            cssStyles.Append(Styles.Input);
        }

        // The segments are joined with a semicolon rather than with a space, since a style that omits
        // its trailing one would otherwise swallow the declaration appended after it.
        if (Styles.Filled is not null && _inputValues[index].HasValue())
        {
            AppendStyle(cssStyles, Styles.Filled);
        }

        if (Styles.Focused is not null && _inputFocusStates[index])
        {
            AppendStyle(cssStyles, Styles.Focused);
        }

        // A Styles object that carries none of the slots of an input leaves nothing to declare, and an
        // empty style attribute on every one of them is noise in the markup rather than a style.
        return cssStyles.Length > 0 ? cssStyles.ToString() : null;
    }

    private static void AppendStyle(StringBuilder styles, string style)
    {
        if (styles.Length > 0 && styles[^1] is not ';')
        {
            styles.Append(';');
        }

        styles.Append(style);
    }

    private string GetInputClasses(int index)
    {
        // The inputs are re-rendered on every keystroke and there is one of these per input, so the common
        // case of a component with neither custom classes nor the merged layout builds no string at all.
        if (Classes is null && Merged is false)
        {
            return _inputValues[index].HasValue() ? "bit-otp-inp bit-otp-fld" : "bit-otp-inp";
        }

        StringBuilder cssClasses = new();

        cssClasses.Append("bit-otp-inp");

        // Only the two ends of a group keep their rounding while the inputs of it are glued together, and
        // only the inputs inside of one share their rule with the input before them.
        if (Merged)
        {
            if (IsGroupStart(index))
            {
                cssClasses.Append(" bit-otp-gst");
            }

            if (IsGroupEnd(index))
            {
                cssClasses.Append(" bit-otp-gnd");
            }
        }

        if (Classes?.Input is not null)
        {
            cssClasses.Append(' ').Append(Classes.Input);
        }

        if (_inputValues[index].HasValue())
        {
            cssClasses.Append(" bit-otp-fld");

            if (Classes?.Filled is not null)
            {
                cssClasses.Append(' ').Append(Classes.Filled);
            }
        }

        if (Classes?.Focused is not null && _inputFocusStates[index])
        {
            cssClasses.Append(' ').Append(Classes.Focused);
        }

        return cssClasses.ToString();
    }

    private async Task HandleOnFocusIn(FocusEventArgs e, int index)
    {
        if (Disabled || IsStaleIndex(index)) return;

        // Nothing but the Focused class and style is painted from the focus state, so a component without either skips
        // the render that the auto advancing focus would otherwise cause on every single keystroke.
        if (HasFocusedStyling) _inputFocusStates[index] = true;
        else SkipEventRender();

        await OnFocusIn.InvokeAsync((e, index));

        // The pull back runs after the callback so that the consumer is told about the input the user
        // actually reached before the focus is corrected, and it is skipped for a component that is only
        // showing a code, where clicking a character is a way of reading it rather than of typing it.
        if (Sequential is false || IsReadOnly || IsDisposed) return;

        // The script moved the focus here past a refused key, whose own answer puts it back.
        if (_keysAfterRefusal is { } refusal && index == refusal.Index + 1) return;

        var emptyIndex = Array.FindIndex(_inputValues, v => v.HasNoValue());

        // A complete code has no empty input to fall back to, so any of its characters stays clickable,
        // and the first empty input itself is exactly where the focus is meant to be.
        if (emptyIndex < 0 || emptyIndex >= index) return;

        await _inputRefs[emptyIndex].FocusSafelyAsync();

        // The input the focus was moved to reports it with an event of its own; this one changed nothing more.
        SkipEventRender();
    }

    private async Task HandleOnFocusOut(FocusEventArgs e, int index)
    {
        if (Disabled || IsStaleIndex(index)) return;

        if (HasFocusedStyling) _inputFocusStates[index] = false;
        else SkipEventRender();

        await OnFocusOut.InvokeAsync((e, index));
    }

    private async Task HandleOnInput(ChangeEventArgs e, int index)
    {
        if (IsStaleIndex(index)) return;

        var oldValue = _inputValues[index];
        var rawValue = e.Value?.ToString() ?? string.Empty;
        var newValue = rawValue.Trim();

        // What the input showed before this event, which is the masking text while a Mask is set. The
        // diff below has to subtract exactly that from the new value to end up with what was typed.
        var oldRendered = GetInputValue(index) ?? string.Empty;

        var handledClear = _handledClearIndex == index;
        var pendingShift = _pendingShiftIndex == index;
        var typedKey = _typedKeyIndex == index;
        var previousRun = _typedRun;
        _handledClearIndex = -1;
        _pendingShiftIndex = -1;
        _typedKeyIndex = -1;
        _typedRun = null;

        var inputEvent = ++_inputEventSequence;
        _latestInputEvents[index] = inputEvent;
        _keysInInput = (index, _keysInInput.Index == index ? _keysInInput.Count + 1 : 1);

        var keysAfterRefusal = _keysAfterRefusal;
        _keysAfterRefusal = null;

        // The values are worked out at once, before anything is awaited, since the render the event is followed
        // by runs at the first await: the input is bound, so whatever this render holds for it is written into it
        // unless it is what the event carried. The one event that waits is the one of the clear the keydown handler
        // owns, which writes the resulting values itself once its own wait is over.
        if (handledClear)
        {
            await Task.Delay(1);
        }

        // The component may have been resized (or taken down altogether) while the delay above was
        // pending, in which case everything below would run past the end of the arrays that the resize
        // replaced.
        if (IsDisposed || IsStaleIndex(index)) return;

        // A later input event of the same input carries what the input holds now, and it is the one that decides:
        // this one, overtaken while it waited, would only restore the value it saw before it - a rejected
        // character's - over the one the later event has just written.
        if (_latestInputEvents.GetValueOrDefault(index) != inputEvent) return;

        // A disabled component is out of reach of every activation the page listens for, so the input event a
        // script or an assistive technology still delivers to it changes nothing and is reported to nobody, the way
        // its key and focus events are not.
        if (Disabled)
        {
            _inputValues[index] = oldValue;
            return;
        }

        if (IsReadOnly || InvalidValueBinding())
        {
            _inputValues[index] = oldValue;

            // Nothing was written, so there is no value to commit and no code that has just been
            // completed either: raising OnFill here would submit the code a read-only component is
            // merely showing.
            // The script has moved the focus on as the key was typed, though, so it is taken back like any refused key's.
            if (IsReadOnly is false)
            {
                await FocusAfterRefusedInput(index, index, inputEvent);
            }

            await OnInput.InvokeAsync((e, index));
            return;
        }

        if (keysAfterRefusal is { } refusal && GetKeyAfterRefusal(refusal.Index, refusal.Text, index, rawValue) is { } key)
        {
            await TakeKeyAfterRefusal(e, index, rawValue, key, Math.Min(refusal.Cursor, _length - 1), inputEvent);
            return;
        }

        if (newValue.HasValue())
        {
            // Keys typed into this input rather than a code written over it: one key behind what the input showed, or
            // one more key behind the run of them its previous input event reported. Focusing an input selects its
            // character, so a key lands behind it only while the focus has not caught up with the keys yet (on Blazor
            // Server) or in the last input, typing on past the end of the code. There a value one key longer than the
            // character is also what a whole code of two characters looks like, so it is a key only when its keydown
            // came first; a Mask is never two characters of a code, so a key behind it is always one.
            var keyBehind = oldRendered.HasValue() && newValue.Length == oldRendered.Length + 1 &&
                            newValue.StartsWith(oldRendered, StringComparison.Ordinal);
            var runGrown = previousRun is { } run && run.Index == index && newValue.Length == run.Value.Length + 1 &&
                           newValue.StartsWith(run.Value, StringComparison.Ordinal);
            var typedKeys = runGrown ||
                            (keyBehind && (index < _length - 1 || Mask.HasValue() || typedKey || newValue.Length < _length));

            // A value as long as the code (separators and spaces included, which the sanitizing drops) that is not keys
            // typed into this input is a whole code written over its character (an auto fill, or the code that comes
            // after a rejected one), so it is taken whole and from the first input: diffed against that character, or
            // against the masking text, a code that starts or ends with the very same text would lose it. An event
            // reporting exactly what the input showed wrote nothing.
            var wholeCode = typedKeys is false && newValue.Length > 1 && newValue.Length >= _length &&
                            newValue != oldRendered;

            var rawDiff = wholeCode ? newValue : DiffValues(oldRendered, newValue, Mask);

            // The focus a key moves on to the next input gets there a round trip later on Blazor Server, so a key
            // typed in between lands behind the character this input already holds. What it extends this input
            // with belongs to the inputs after it, where it would have landed had the focus already been there.
            var typedAhead = wholeCode is false && index < _length - 1 && oldRendered.HasValue() &&
                             newValue.Length > oldRendered.Length &&
                             newValue.StartsWith(oldRendered, StringComparison.Ordinal);
            var targetIndex = typedAhead ? index + 1 : index;

            if (typedKeys && newValue.Length > oldRendered.Length)
            {
                _typedRun = (index, newValue);
            }

            if (typedAhead)
            {
                _inputValues[index] = oldValue;
            }

            if (rawDiff.Length > 1)
            {
                // A chunk of characters arrives here when the browser fills the inputs itself or when
                // a paste slips past the clipboard handler. It goes through the very same steps as one
                // that arrives through the clipboard, so that the two can never disagree: the transformer
                // of the consumer first, then the filtering, and it is filtered rather than rejected.
                var sanitized = SanitizeValue(TransformPastedValue(rawDiff));

                if (sanitized.HasNoValue())
                {
                    _inputValues[index] = oldValue;

                    await FocusAfterRefusedInput(targetIndex, index, inputEvent);

                    await OnInvalid.InvokeAsync((rawDiff, index));
                }
                else
                {
                    // A whole code starts at the first input even when the sanitizing has dropped some of its
                    // characters (one the Type does not allow), which would otherwise land it where it was written,
                    // and it replaces the code: what it leaves over of the old one is not mixed into the new one.
                    var startIndex = wholeCode ? 0 : GetChunkStartIndex(sanitized.Length, targetIndex);

                    SetInputsValue(sanitized, startIndex, clearRest: wholeCode);

                    CurrentValueAsString = string.Join(string.Empty, _inputValues);

                    await FocusAfterCode(startIndex, index);

                    await OnInput.InvokeAsync((e, index));
                    await CallOnFill();
                    return;
                }
            }
            else
            {
                // A single keystroke is not a chunk, so the transformer of the consumer has no part in it
                // and only the casing and the digit normalization are applied.
                var diff = TransformValue(rawDiff);

                if (diff.HasNoValue())
                {
                    // An input event that did not change what the input is showing (a step of an IME, or a
                    // keystroke the browser took back on its own) leaves nothing to write, and writing the
                    // nothing it left would delete the character that the input still shows.
                    _inputValues[index] = oldValue;
                }
                else if (IsAllowedValue(diff) is false)
                {
                    _inputValues[index] = oldValue;
                    _keysAfterRefusal = (index, rawValue, targetIndex);

                    await FocusAfterRefusedInput(targetIndex, index, inputEvent);

                    await OnInvalid.InvokeAsync((diff, index));
                }
                else
                {
                    _inputValues[targetIndex] = diff;

                    // Commit the current value before moving the focus to the next input.
                    // Auto-advancing the focus raises the focusout/focusin DOM events (and the
                    // consumer's OnFocusOut/OnFocusIn callbacks) synchronously while this method
                    // is awaiting FocusAsync. If the value is committed afterwards, those focus
                    // callbacks observe a stale, incomplete value. So we set it here first.
                    CurrentValueAsString = string.Join(string.Empty, _inputValues);

                    // Moved only while the focus is still where this key left it: keys typed since have moved it on.
                    int nextIndex = targetIndex + 1;
                    if (nextIndex < _length)
                    {
                        await FocusAfterInput(nextIndex, index, keys: null, GetClicks());
                    }

                    await OnInput.InvokeAsync((e, index));
                    await CallOnFill();
                    return;
                }
            }
        }
        else if (handledClear)
        {
            // The keydown handler owns this clear: it already wrote the resulting values (and ran the
            // auto shift) while this method was awaiting above, so nothing is written here.
        }
        else if (pendingShift is false && rawValue.Length > 0)
        {
            // The input is holding whitespace and nothing else, which is what a pressed space bar leaves
            // behind: the focused input is selected, so the space replaces the character that was in it.
            // No code is ever made of whitespace, and taking the branch below would let an invisible
            // keystroke delete a character the user had already typed, so it is refused the way any other
            // rejected character is.
            _inputValues[index] = oldValue;

            await OnInvalid.InvokeAsync((rawValue, index));
        }
        else if (pendingShift)
        {
            ShiftInputValues(index);
        }
        else
        {
            _inputValues[index] = null;
        }

        CurrentValueAsString = string.Join(string.Empty, _inputValues);

        await OnInput.InvokeAsync((e, index));
        await CallOnFill();
    }

    /// <summary>
    /// The key an input event reports when it is the next one typed after a refused key, before the focus was put back
    /// for it: into the input after the one of the key before, where the script had moved the focus on to, or into the
    /// very same one, behind that key or (once a render has taken it back out) on its own.
    /// </summary>
    private static string? GetKeyAfterRefusal(int previousIndex, string? previousText, int index, string text)
    {
        // A key typed right after a click is one of the input clicked alone.
        if (previousText is null) return index == previousIndex && text.Length == 1 ? text : null;

        if (index != previousIndex && index != previousIndex + 1) return null;

        var key = index == previousIndex && text.Length > previousText.Length && text.StartsWith(previousText, StringComparison.Ordinal)
                    ? text[previousText.Length..]
                    : text;

        return key.Length == 1 ? key : null;
    }

    /// <summary>
    /// Writes a key typed after a refused one (see <see cref="_keysAfterRefusal"/>) into the input it belongs to rather
    /// than the one it was typed into, which goes back to what it held.
    /// </summary>
    private async Task TakeKeyAfterRefusal(ChangeEventArgs e, int index, string text, string key, int cursor, int inputEvent)
    {
        var value = TransformValue(key);
        var allowed = IsAllowedValue(value);

        if (allowed)
        {
            _inputValues[cursor] = value;
            cursor = Math.Min(cursor + 1, _length - 1);
        }

        _keysAfterRefusal = (index, text, cursor);

        // Committed before the focus moves, like any other key (see HandleOnInput).
        CurrentValueAsString = string.Join(string.Empty, _inputValues);

        await FocusAfterRefusedInput(cursor, index, inputEvent);

        if (allowed is false)
        {
            await OnInvalid.InvokeAsync((value, index));
        }

        await OnInput.InvokeAsync((e, index));
        await CallOnFill();
    }

    private async Task HandleOnKeyDown(KeyboardEventArgs e, int index)
    {
        _handledClearIndex = -1;
        _pendingShiftIndex = -1;

        // A key that edits or moves on its own acts on the input it is pressed in, and so do the keys typed after it.
        if ((e.Code.HasValue() ? e.Code : e.Key) is "Backspace" or "Delete" or "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" or "Home" or "End")
        {
            _keysAfterRefusal = null;
        }

        // A key that types a character (or one an IME or a virtual keyboard has yet to name), which the input event
        // right after it reports; a shortcut types nothing.
        _typedKeyIndex = (e.Key is { Length: 1 } or "Unidentified" or "Process") && e.CtrlKey is false && e.MetaKey is false
                             ? index
                             : -1;

        if (Disabled || IsStaleIndex(index)) return;

        // A keystroke that identifies itself with neither of the two is nothing the navigation can act
        // on, but it is still a keystroke the consumer asked to be told about.
        if (e.Code is not null || e.Key is not null)
        {
            try
            {
                await NavigateInput(e.Code ?? string.Empty, e.Key ?? string.Empty, index);
            }
            catch (OperationCanceledException)
            {
                // An arrow the user moved on from before its direction came back (a Tab right after it) moves the
                // focus nowhere (see IsRtlArrowAsync); it is still a keystroke the consumer asked to be told about.
            }
        }

        await OnKeyDown.InvokeAsync((e, index));
    }

    private async Task HandleOnPaste(ClipboardEventArgs e, int index)
    {
        if (Disabled) return;

        await OnPaste.InvokeAsync((e, index));
    }

    private async Task NavigateInput(string code, string key, int index)
    {
        int nextIndex = Math.Min(index + 1, _length - 1);
        int previousIndex = Math.Max(index - 1, 0);

        if (code is "Backspace" || key is "Backspace")
        {
            // Arrow navigation stays available in the states below, since it changes nothing but the
            // focus; only the two keys that clear a character bail out here.
            if (IsReadOnly || InvalidValueBinding()) return;

            if (_inputValues[index].HasValue())
            {
                // The browser clears the input itself, which raises an input event right after this
                // handler, so the value is left to that event (and the auto shift is deferred to it, so
                // that the two never race over it). The focus deliberately stays where it is: moving it
                // back here would send the character that the user retypes into the wrong input, which
                // is exactly what correcting the last character of a code needs to do.
                if (AutoShift)
                {
                    _pendingShiftIndex = index;
                }

                return;
            }

            // An input that is already empty gives Backspace nothing to delete, so it deletes the
            // character before it and follows it, the way the very same key behaves in a single input
            // holding the whole code. No input event is raised for an empty input, which is why the
            // value is written right here.
            if (index == 0) return;

            if (AutoShift)
            {
                ShiftInputValues(previousIndex);
            }
            else
            {
                _inputValues[previousIndex] = null;
            }

            CurrentValueAsString = string.Join(string.Empty, _inputValues);

            await _inputRefs[previousIndex].FocusSafelyAsync();

            await CallOnFill();
            return;
        }

        if (code is "Delete" || key is "Delete")
        {
            // Arrow navigation stays available in the states below, since it changes nothing but the
            // focus; only the two keys that clear a character bail out here.
            if (IsReadOnly || InvalidValueBinding()) return;

            // Unlike Backspace, Delete on a collapsed caret is a no-op in the browser, so the input is
            // cleared here and the (possible) input event is told to keep this result. The flag is set
            // before the first await because the input event is dispatched while this method is
            // suspended, and it reads the flag as soon as it starts.
            _handledClearIndex = index;

            await Task.Delay(1);

            // The component may be gone (or resized into one that no longer has this input) by the time the
            // delay above resumes, in which case writing the value and asking the browser for the focus
            // would run against a disposed component or past the end of the arrays of the resized one.
            if (IsDisposed || IsStaleIndex(index)) return;

            if (AutoShift)
            {
                ShiftInputValues(index);
            }
            else
            {
                _inputValues[index] = null;
            }

            CurrentValueAsString = string.Join(string.Empty, _inputValues);

            await _inputRefs[index].FocusSafelyAsync();

            await CallOnFill();
            return;
        }

        // The physical key is preferred, since it is the one that identifies the arrows independently of
        // the keyboard layout, but a few mobile keyboards report the key alone, so it stands in for it.
        var navKey = code is "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" or "Home" or "End"
                        ? code
                        : key;

        // The direction the row is laid out in, a page's or a content's included, read only for the keys that
        // act on it since one Dir does not name costs a round trip.
        var rtl = Vertical is false && await IsRtlArrowAsync(_js, navKey);

        // The component may be gone, or resized into one that no longer has this input, by the time the
        // direction comes back, so the neighbours are taken from the length it has now.
        if (IsDisposed || IsStaleIndex(index)) return;

        nextIndex = Math.Min(index + 1, _length - 1);
        previousIndex = Math.Max(index - 1, 0);

        var targetIndex = navKey switch
        {
            "ArrowLeft" => Vertical ? index : ((rtl ^ Reversed) ? nextIndex : previousIndex),
            "ArrowRight" => Vertical ? index : ((rtl ^ Reversed) ? previousIndex : nextIndex),
            "ArrowUp" => Vertical ? (Reversed ? nextIndex : previousIndex) : index,
            "ArrowDown" => Vertical ? (Reversed ? previousIndex : nextIndex) : index,
            // Home and End address the code rather than the layout, so they always land on the input
            // holding the first and the last character of it, whichever way the inputs are rendered.
            "Home" => 0,
            "End" => _length - 1,
            _ => -1 // For Tab key
        };

        // Asking the browser to focus the input that already has the focus raises no event and changes
        // nothing, so the round trip is skipped for the keys that land back where they started: an arrow
        // pressed at either end of the code, or the vertical pair of arrows in a horizontal row.
        if (targetIndex is not -1 && targetIndex != index)
        {
            // A horizontal arrow can still be overtaken by a Tab after its direction came back, while the focus it
            // asks for is on its way; the script drops it then (see BitOtpInput.ts focusAfterArrow).
            var target = _inputRefs[targetIndex];

            if (navKey is "ArrowLeft" or "ArrowRight")
            {
                await ElementReferenceExtensions.FocusSafelyAsync(() => _js.BitOtpInputFocusAfterArrow(target));
            }
            else
            {
                await target.FocusSafelyAsync();
            }
        }
    }

    /// <summary>
    /// The input that a chunk of characters arriving at once (a paste, an SMS auto fill, or a multi
    /// character input event) starts at.
    /// </summary>
    private int GetChunkStartIndex(int chunkLength, int index)
    {
        // A code that fills the whole component always lands on the first input, no matter which one
        // received it, since anything else would drop its leading characters. A shorter one is inserted
        // where the user pasted it.
        var startIndex = chunkLength >= _length ? 0 : Math.Clamp(index, 0, _length - 1);

        if (Sequential is false) return startIndex;

        // A component asked to keep the code free of holes cannot let a chunk land past the first input
        // left to fill either, otherwise a paste would punch the very hole the typing is kept away from.
        // A complete code has none, in which case the chunk simply overwrites where it arrived.
        var emptyIndex = Array.FindIndex(_inputValues, v => v.HasNoValue());

        return emptyIndex < 0 ? startIndex : Math.Min(startIndex, emptyIndex);
    }

    private void ShiftInputValues(int index)
    {
        for (int i = index; i < _length; i++)
        {
            _inputValues[i] = i < _length - 1 ? _inputValues[i + 1] : null;
        }
    }

    /// <param name="value">The characters to write into the inputs, which are filtered on their way in.</param>
    /// <param name="startIndex">The index of the input that the first of those characters lands in.</param>
    /// <param name="clearRest">
    /// Whether the inputs the value does not reach are emptied. A value assigned to the component is the
    /// whole code, so everything it leaves over has to go; a chunk that arrives at one input (a paste or an
    /// auto fill) only replaces as many characters as it brings, so pasting a single character into the
    /// middle of a code must not take the rest of it down with it.
    /// </param>
    private void SetInputsValue(string? value, int startIndex = 0, bool clearRest = true)
    {
        var chars = SanitizeValue(value).ToCharArray();

        for (int i = startIndex; i < _length; i++)
        {
            var charIndex = i - startIndex;

            if (charIndex < chars.Length)
            {
                _inputValues[i] = chars[charIndex].ToString();
            }
            else
            {
                if (clearRest is false) return;

                _inputValues[i] = null;
            }
        }
    }

    /// <summary>
    /// Takes the focus back to where a refused key has to be typed again: the script has moved it on as the key was
    /// typed (BitOtpInput.ts). The render that takes the key back out of the input goes first, as writing into the
    /// focused input leaves the caret behind its character and the next key would land behind it rather than over it,
    /// and the script selects the character as the focus gets there.
    /// </summary>
    private async Task FocusAfterRefusedInput(int targetIndex, int index, int inputEvent)
    {
        var keys = _keysInInput.Count;
        var clicks = GetClicks();

        // On WebAssembly this still runs within the event of the key, so the script is told before it moves the focus on.
        if (OperatingSystem.IsBrowser())
        {
            await ElementReferenceExtensions.FocusSafelyAsync(() => _js.BitOtpInputAnswerInput(_inputRefs[index]));
        }

        await Task.Yield();

        if (IsDisposed || IsStaleIndex(targetIndex) || IsStaleIndex(index)) return;

        var overtaken = await FocusAfterInput(targetIndex, index, keys, clicks);

        // The keys typed before the focus was put right have all been heard of by now, as the browser reports in order. A
        // call that failed put nothing right, so the next key is still typed where the script had moved the focus on to.
        if (overtaken is false && _inputEventSequence == inputEvent)
        {
            _keysAfterRefusal = null;
            _keysInInput = (index, 0);
        }
    }

    // A Sequential code still being filled is not typed where it is clicked (see _ClickInput), so its answers stand.
    private int? GetClicks() => Sequential && _inputValues.Any(v => v.HasNoValue()) ? null : _clicks;

    /// <returns>Whether the key was overtaken, or null when the script did not get to act on the call.</returns>
    private async Task<bool?> FocusAfterInput(int targetIndex, int index, int? keys, int? clicks)
    {
        bool? overtaken = null;

        await ElementReferenceExtensions.FocusSafelyAsync(async () =>
        {
            overtaken = await _js.BitOtpInputFocusAfterInput(_inputRefs[targetIndex], _inputRefs[index], keys, GetInputValue(index), clicks);
        });

        return overtaken;
    }

    /// <summary>
    /// Moves the focus to the first input left to fill after a chunk of characters landed in the
    /// component at once (a paste, an SMS auto fill, or a multi character input event), which is the
    /// input right after the ones that were just written whenever there is one.
    /// </summary>
    private async Task FocusFirstEmptyInput(int fromIndex)
    {
        await _inputRefs[GetFirstEmptyIndex(fromIndex)].FocusSafelyAsync();
    }

    /// <summary>
    /// Moves the focus on from a code written into an input at once, unless the user is somewhere else on the page by
    /// then: a code typed before the app started is handed over whenever it starts (see TakeOverPrerenderedText).
    /// </summary>
    private async Task FocusAfterCode(int fromIndex, int index)
    {
        await ElementReferenceExtensions.FocusSafelyAsync(() => _js.BitOtpInputFocusAfterCode(_inputRefs[GetFirstEmptyIndex(fromIndex)], _inputRefs[index]));
    }

    private int GetFirstEmptyIndex(int fromIndex)
    {
        var emptyIndex = Array.FindIndex(_inputValues, Math.Clamp(fromIndex, 0, _length - 1), v => v.HasNoValue());

        if (emptyIndex < 0)
        {
            emptyIndex = Array.FindIndex(_inputValues, v => v.HasNoValue());
        }

        return emptyIndex < 0 ? _length - 1 : emptyIndex;
    }

    /// <summary>
    /// Follows a value that the consumer put into the inputs (a bound value, or a change of the restrictions
    /// that rewrote the code) with the guard of <see cref="OnFill"/>. Any value other than the completed code
    /// that OnFill was raised for last - cleared, cut short, or replaced by another complete code - takes that
    /// code out of the inputs, so entering it again, even whole (an SMS or a browser auto fill, a paste), is
    /// a new fill. The code is only set aside though: handing the very same code back before the user has
    /// changed anything shows the code that was already reported, and closes the guard over it again.
    /// </summary>
    private void UpdateFillGuardForAppliedValue(string appliedValue)
    {
        if (appliedValue == _lastFilledValue) return;

        if (_lastFilledValue is not null)
        {
            _displacedFilledValue = _lastFilledValue;
            _lastFilledValue = null;
        }
        else if (_displacedFilledValue is not null && appliedValue == _displacedFilledValue)
        {
            _lastFilledValue = _displacedFilledValue;
            _displacedFilledValue = null;
        }
    }

    private async Task CallOnFill()
    {
        var value = CurrentValue;

        // Every change that reaches here is the user's (or a Clear of the consumer's), so the code the
        // consumer took out of the inputs is no longer the one being shown back, whatever it is now.
        _displacedFilledValue = null;

        if (value?.Length != _length)
        {
            _lastFilledValue = null;
            return;
        }

        // Without this guard the callback would fire again on every keystroke that lands on an already
        // complete code, which typically re-triggers the consumer's "submit the code" logic.
        // An attempt that is over with the rejection still on was refused, though, and the code can be sent again: a
        // consumer that leaves its message on and refuses the next attempt with the very same one changes no parameter,
        // so nothing else tells the component about it.
        if (_lastFilledValue == value && (_isFillAnswered && HasError) is false) return;

        var attempt = ++_fillAttempt;
        _isFillAnswered = false;
        _lastFilledValue = value;

        if (BlurOnFill)
        {
            await BlurAsync();
        }

        if (IsDisposed) return;

        await OnFill.InvokeAsync(value);

        // Submitted after the callback on purpose, so that whatever the consumer switches on in it (the
        // Loading of the round trip above all) is already in place when the submit handler of the form runs.
        if (AutoSubmit && IsDisposed is false && IsRendered)
        {
            try
            {
                await _js.BitOtpInputSubmit(RootElement);
            }
            catch (JSDisconnectedException) { } // the circuit may already be gone at this point.
        }

        // A newer attempt has an answer of its own to wait for.
        if (attempt == _fillAttempt)
        {
            _isFillAnswered = true;
        }
    }

    private bool IsAllowedValue(string value) => value.All(IsAllowedChar);

    private bool IsAllowedChar(char value)
    {
        // A code copied out of a message brings more than its own characters along: the bidi marks that a
        // right-to-left message is written with, the zero width joiners of the scripts that need them and
        // the byte order mark that a few clipboards prepend are all invisible, so they would fill the boxes
        // with characters the user cannot see and hand the server a code it never issued. The control
        // characters are dropped for the very same reason. Neither of them is a character a code is ever
        // made of, so no input type and no pattern has to be consulted about them.
        // Whitespace belongs to the very same set: a code is copied out of messages that wrap and space it,
        // and a space typed into a box would fill it with a character that cannot be seen and cannot be told
        // apart from an empty box.
        if (char.IsWhiteSpace(value)) return false;

        if (char.IsControl(value) || char.GetUnicodeCategory(value) is UnicodeCategory.Format) return false;

        // A character outside of the basic plane (an emoji above all) is a pair of chars rather than one,
        // and every input of the component holds a single char, so letting one through would split it into
        // the two halves of a character that no font can draw and no server can read back.
        if (char.IsSurrogate(value)) return false;

        // int.TryParse used to stand in for the numeric check, which rejected any numeric code longer
        // than int.MaxValue has digits and accepted a leading sign.
        if (Type is BitInputType.Number && char.IsAsciiDigit(value) is false) return false;

        var regex = GetPatternRegex();
        if (regex is null) return true;

        try
        {
            return regex.IsMatch(value.ToString());
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private Regex? GetPatternRegex()
    {
        if (Pattern.HasNoValue())
        {
            _patternSource = null;
            _patternRegex = null;
            return null;
        }

        if (_patternSource == Pattern) return _patternRegex;

        _patternSource = Pattern;

        try
        {
            // The timeout keeps a pathological expression from stalling the render loop on every
            // keystroke, and an expression that does not compile is simply not applied.
            _patternRegex = new Regex(Pattern!, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        }
        catch (ArgumentException)
        {
            _patternRegex = null;
        }

        return _patternRegex;
    }

    private string SanitizeValue(string? value)
    {
        if (value.HasNoValue()) return string.Empty;

        // Every kind of whitespace is dropped by IsAllowedChar rather than the space character alone, which
        // is what lets a code copied out of a message that wraps or spaces it still fill the inputs.
        return new string([.. TransformValue(value!).Where(IsAllowedChar)]);
    }

    private string TransformPastedValue(string value)
    {
        if (PasteTransformer is null) return value;

        try
        {
            return PasteTransformer(value) ?? string.Empty;
        }
        catch
        {
            // The transformer of the consumer runs in the middle of a paste, so an exception thrown out of
            // it would take the whole component down with it. The chunk is left untouched instead, which
            // falls back to the filtering that the component would have done without a transformer at all.
            return value;
        }
    }

    private string TransformValue(string value)
    {
        // The invariant casing on purpose: a code is a sequence of symbols rather than a word, so the
        // casing rules of the current culture (the dotless i of Turkish above all) must not take part.
        // Asking for both cases at once is a contradiction rather than an order to apply, so the upper
        // case one is picked and the other is ignored instead of the two undoing each other.
        if (Uppercase)
        {
            value = value.ToUpperInvariant();
        }
        else if (Lowercase)
        {
            value = value.ToLowerInvariant();
        }

        if (NormalizeDigits)
        {
            value = ToAsciiDigits(value);
        }

        return value;
    }

    private static string ToAsciiDigits(string value)
    {
        // Every decimal digit of Unicode carries the number it stands for, whichever numbering system it
        // belongs to, so the whole set of them is covered without a table of the single alphabets. The
        // common case of a code that is already written in ASCII allocates nothing.
        if (value.All(c => char.IsDigit(c) is false || char.IsAsciiDigit(c))) return value;

        return new string([.. value.Select(c => char.IsDigit(c) && char.IsAsciiDigit(c) is false
                                                ? (char)('0' + (int)char.GetNumericValue(c))
                                                : c)]);
    }

    private static string DiffValues(string oldValue, string newValue, string? mask)
    {
        var oldLength = oldValue.Length;
        var newLength = newValue.Length;

        // A box under a Mask shows the masking text whatever it holds, so an event reporting exactly that
        // text wrote nothing. It is answered before the single character shortcut below, which would
        // otherwise take a Mask of one character as the character that had just been typed and write the
        // masking glyph into the code itself. A longer Mask needs no shortcut of its own: the event is the
        // old value repeated, which the prefix test further down already diffs down to nothing. The same
        // event with no Mask set is a real keystroke - the focus handler selects the character a box holds,
        // so typing the very same character over it reports a value equal to the old one and still has to
        // be written and still has to move the focus on.
        if (newValue == oldValue && mask.HasValue()) return string.Empty;

        if (newLength == 1) return newValue;
        if (newLength < oldLength) return newValue;

        if (newValue[..oldLength] == oldValue) return newValue[oldLength..newLength];

        if (newValue.Substring(newLength - oldLength, oldLength) == oldValue) return newValue[..(newLength - oldLength)];

        return newValue;
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        await base.DisposeAsync(disposing);

        if (_dotnetObj is not null)
        {
            // The script's listeners still call back through the reference until they are removed.
            await _dotnetObj.DisposeAfterAsync(() => _js.BitOtpInputDispose(UniqueId));
        }
    }
}
