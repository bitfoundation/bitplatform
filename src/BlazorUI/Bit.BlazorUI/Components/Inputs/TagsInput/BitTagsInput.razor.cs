using System.Text.RegularExpressions;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// A TagsInput (also known as a chips or token input) turns free text into a list of short values: the user
/// types a tag, confirms it with the Enter key (or with a separator character of your own), and it becomes a
/// removable chip sitting in front of the input. It binds to an <see cref="ICollection{T}"/> of strings, splits
/// pasted text over its separators, caps the number of tags and the length of each of them, rejects the ones
/// that fail a pattern or a validator of yours, normalizes them through a transformer, and reports every one of
/// those rejections. The chips form an accessible list that the arrow keys walk through, each of them removable
/// with the keyboard as well as with its dismiss button - unless a predicate of yours pins it in place - and each
/// correctable in place and movable within the list, with a long list folded away behind a chip rather than grown
/// into a wall, and a spinner for the suggestions the field is still fetching. Every change can be watched or
/// called off before it happens, the whole component can be driven from code, its look and its rules can be
/// cascaded to a whole form through <see cref="BitTagsInputParams"/>, and the whole thing takes part in an
/// EditForm like any other input.
/// </summary>
public partial class BitTagsInput : BitInputBase<ICollection<string>?>
{
    private static readonly string[] _emptySeparators = [];

    // The OnInput of a field whose suggestions are fetched is one request per keystroke unless it is
    // rate limited, which is what DebounceTime and ThrottleTime are for. Only the callback is delayed:
    // the text itself is always tracked as it is typed, since the tag Enter commits is read from it.
    // Made with the first text typed.
    private BitInputRateLimiter<string>? _rateLimiter;

    [Inject] private IJSRuntime _js { get; set; } = default!;

    private bool _hasFocus;
    private string _inputText = string.Empty;
    private string _InputId => field ??= $"BitTagsInput-{UniqueId}-input";
    private string _LabelId => field ??= $"BitTagsInput-{UniqueId}-label";
    private string _ListId => field ??= $"BitTagsInput-{UniqueId}-list";
    private string _TagsId => field ??= $"BitTagsInput-{UniqueId}-tags";
    private string _HintId => field ??= $"BitTagsInput-{UniqueId}-hint";
    private string _FixedHintId => field ??= $"BitTagsInput-{UniqueId}-fixed-hint";
    private string _CountId => field ??= $"BitTagsInput-{UniqueId}-count";
    private string _PrefixId => field ??= $"BitTagsInput-{UniqueId}-prefix";
    private string _SuffixId => field ??= $"BitTagsInput-{UniqueId}-suffix";
    private string _DescriptionId => field ??= $"BitTagsInput-{UniqueId}-description";
    private string _ErrorId => field ??= $"BitTagsInput-{UniqueId}-error";
    private string _ErrorLabelId => field ??= $"BitTagsInput-{UniqueId}-error-label";
    private bool _hasLiveRegion;
    private bool _tagsExpanded;
    private string? _separatorsJson;
    private string[] _separators = _emptySeparators;

    // The script commits the text a typed separator closes on its own (see _CommitSeparatedText), emptying the input
    // in the very keystroke so that what is typed while the commit is on its way lands in an empty field. A text it
    // could not commit is handed back into the input by the script, and the input event that reports it is the one
    // keystroke that must not take back the mark of the refusal it comes with.
    private string? _handedBackText;
    private DotNetObjectReference<BitTagsInput>? _dotnetObj;
    private Regex? _patternRegex;
    private bool _patternTimedOut;
    private string? _announcement;

    // A screen reader only re-reads a live region that actually changed, so the very same message said
    // twice in a row (the same tag rejected again, the same one added twice) would go unheard. The id
    // keys the element the message sits in, which makes every announcement replace an element rather
    // than only rewrite a text that may not have changed.
    private int _announcementId;

    // The tag that currently owns the single tab stop of the list (roving tabindex), and the one the
    // focus has to be moved to after the next render, once the element it belongs to exists again.
    private int _focusedTagIndex = -1;
    private int _pendingFocusTagIndex = -1;
    private bool _pendingFocusInput;
    private ElementReference[] _tagRefs = [];

    // The tag that is being edited in place, along with the text of the little input that replaces it.
    private int _editingTagIndex = -1;
    private string _editText = string.Empty;
    private bool _pendingFocusEdit;
    // Whether that edit is opened over its whole text or carried on from the end of it: an edit that is
    // opened is typed over, one that was handed back after a refusal is corrected.
    private bool _selectsEditOnFocus;
    private ElementReference _editInputRef;

    // The tag being dragged and the one it is currently hovering over, which is what the pointer
    // equivalent of the Alt+arrow reordering is drawn and carried out with.
    private int _draggingTagIndex = -1;
    private int _dragOverTagIndex = -1;

    // The tag picked up with its handle and waiting to be put down, which is the reordering of a pointer
    // that cannot drag: a touch screen, a switch, a head pointer. A drag is one gesture, this is two taps.
    private int _pickedUpTagIndex = -1;

    // The last rejection, kept until the user does something about it: a tag that is refused is otherwise
    // refused invisibly, the Enter key simply appearing to do nothing to everyone but a screen reader. The
    // field wears the invalid color while it stands, and the tag the refused one collided with is marked
    // along with it, since "you already have this one" is only an answer if it says which one.
    private BitTagsInputInvalidReason _invalidReason;
    private int _duplicateTagIndex = -1;

    // The sentence that says why the last tag was refused, which is both what the live region announces
    // and what ShowInvalidMessage draws under the field: a refusal that can be seen but not read is only
    // half an answer (WCAG 2.2, SC 3.3.1).
    private string? _invalidMessage;

    // The tags as the field itself last left them, which is what tells a list the parent replaced from
    // code apart from the one the field just handed it back through the binding. A copy rather than the
    // reference, since a parent may change the very collection it bound in place.
    private string[]? _knownTags;

    private string? _inputMode;
    private string? _enterKeyHint;



    /// <summary>
    /// Gets or sets the cascading parameters for the tags input component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple tags input
    /// components through the <see cref="BitParams"/> component. What travels down is the configuration of the
    /// field - its look, its rules, its wording - and not its value: <c>Value</c>, <c>DefaultValue</c>,
    /// <c>Name</c>, <c>Required</c> and <c>ReadOnly</c> belong to the one field that holds them and are written
    /// on the component itself.
    /// </remarks>
    [CascadingParameter(Name = BitTagsInputParams.ParamName)]
    public BitTagsInputParams? CascadingParameters { get; set; }



    /// <summary>
    /// The format of the message announced by screen readers when a tag is added, where {0} is the tag.
    /// The default is "{0} added.". Set it to an empty string to keep the addition from being announced.
    /// </summary>
    [Parameter] public string? AddedAnnouncementFormat { get; set; }

    /// <summary>
    /// The format of the message announced by screen readers when several tags are added at once (a
    /// pasted list, most of the time), where {0} is how many of them there were. The default is
    /// "{0} tags added." - a count rather than the tags themselves, since reading fifty names out is not
    /// a confirmation but a wall. Set it to an empty string to keep the addition from being announced.
    /// A single tag is always announced with <see cref="AddedAnnouncementFormat"/> instead.
    /// </summary>
    [Parameter] public string? AddedManyAnnouncementFormat { get; set; }

    /// <summary>
    /// Lets a tag be moved within the list, in the three ways the three kinds of user have: dragging the
    /// chip onto the position it should take; two taps, one on the handle the chip grows at its start and
    /// one on the tag whose place it should take, for every pointer that cannot drag at all - a touch
    /// screen, a switch, a head pointer (WCAG 2.2, SC 2.5.7); and from the keyboard, Alt with the arrow
    /// keys walking the focused tag one position at a time and Alt with Home or End sending it to either
    /// end. None of the three is a fallback of the others, and the focus stays on the tag that moved so
    /// that several steps can be taken in a row.
    /// </summary>
    [Parameter] public bool AllowReorder { get; set; }

    /// <summary>
    /// Sets the autocomplete html attribute of the input element. It defaults to <c>off</c>, since the
    /// browser's own autofill would otherwise be offered over the suggestion list of the field - and what it
    /// saved for a single line text box is the last tag that was typed rather than the list the field holds.
    /// Set it to a token of your own (<c>email</c>, <c>off</c>, a one-time-code, ...) where the field collects
    /// values the browser does know about, such as a row of recipients.
    /// </summary>
    [Parameter] public string? AutoComplete { get; set; }

    /// <summary>
    /// Whether the input should receive focus on first render.
    /// </summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Turns the Backspace pressed on an empty input from a removal into a correction: the last tag is taken
    /// off the list and its text is put back into the input, ready to be fixed and confirmed again, rather
    /// than simply disappearing. It is what makes the key forgiving on a list that took a while to build,
    /// since a tag removed by a keystroke has no undo of its own. <see cref="NoBackspaceRemove"/> still wins
    /// over it, the key doing nothing at all then.
    /// </summary>
    [Parameter] public bool BackspaceEditsLastTag { get; set; }

    /// <summary>
    /// When set to true, pressing Enter (or a confirm key) while the input is empty will not be
    /// suppressed, allowing the event to propagate (e.g., to submit a form).
    /// </summary>
    [Parameter] public bool CancelConfirmKeysOnEmpty { get; set; }

    /// <summary>
    /// A predicate deciding which tags the user is allowed to take off the list, for the values a field
    /// holds but does not let go of: the owner of the document among its editors, the tag a saved filter
    /// is built on. A tag it turns down is drawn without a dismiss button, ignores the Delete and
    /// Backspace keys, is left where it is by the Backspace pressed on the empty input, and stays behind
    /// when the field is cleared - so "clear" empties the field of everything it can be emptied of. It is
    /// still editable and still movable, since neither takes the tag away. It is called for every drawn
    /// tag on every render, so it should be a lookup rather than a computation, and an exception thrown
    /// out of it leaves the tag removable rather than locking it into the list for good.
    /// <br />
    /// It governs what the user may do, not what the consumer may: <see cref="RemoveTagAsync"/> and
    /// <see cref="RemoveTagAtAsync"/> name a tag outright and take it off whatever this says, exactly as
    /// <see cref="MoveTagAsync"/> moves one without <see cref="AllowReorder"/>.
    /// </summary>
    [Parameter] public Func<string, bool>? CanRemoveTag { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the component.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitTagsInputClassStyles? Classes { get; set; }

    /// <summary>
    /// Accessible label of the clear button, for the benefit of screen readers and of localization.
    /// The default is "Clear all tags".
    /// </summary>
    [Parameter] public string? ClearButtonAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon of the clear button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="ClearButtonIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? ClearButtonIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the clear button from the built-in Fluent UI icons.
    /// Defaults to Clear when not set.
    /// </summary>
    [Parameter] public string? ClearButtonIconName { get; set; }

    /// <summary>
    /// The tooltip of the clear button, which is what the pointer reads rather than the screen reader.
    /// It falls back to the <see cref="ClearButtonAriaLabel"/> and then to "Clear all tags".
    /// </summary>
    [Parameter] public string? ClearButtonTitle { get; set; }

    /// <summary>
    /// The format of the message announced by screen readers when every tag is removed at once, where
    /// {0} is how many of them there were. The default is "{0} tags removed." - a count rather than the
    /// tags themselves, since reading fifty names out is not a confirmation but a wall. Set it to an
    /// empty string to keep the clearing from being announced.
    /// </summary>
    [Parameter] public string? ClearedAnnouncementFormat { get; set; }

    /// <summary>
    /// Throws away whatever text is still sitting in the input when the field loses the focus, so that a
    /// half typed word is not found again, hours later, in a field the user believes they finished with.
    /// It runs after the text has had its chance to become a tag, so on its own it only takes away what was
    /// refused; paired with <see cref="NoAddOnBlur"/> it makes leaving the field cancel what was being typed.
    /// </summary>
    [Parameter] public bool ClearOnBlur { get; set; }

    /// <summary>
    /// The color role of the tags input (Primary by default). It is carried by the tags themselves, the way
    /// a <see cref="BitTag"/> carries it, and by the border and the focus ring of the focused field, so that
    /// the component follows the color of the form it sits in rather than only lighting up while it is
    /// focused. How much of it the tags are painted with is decided by the <see cref="TagVariant"/>.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-TagsInput-*</c> color variables it paints (the chip colors of the
    /// tag variant, the focus ring and rule of the field, the spinner); left unset, the tags input is primary unless
    /// those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The string comparison used to tell one tag from another, which is what decides whether a tag is a
    /// duplicate of one that is already in the list. It defaults to <see cref="StringComparison.Ordinal"/>,
    /// so "Blazor" and "blazor" are two different tags; pass
    /// <see cref="StringComparison.OrdinalIgnoreCase"/> to treat them as one.
    /// </summary>
    [Parameter] public StringComparison Comparison { get; set; } = StringComparison.Ordinal;

    /// <summary>
    /// How long, in milliseconds, the field waits for the typing to stop before raising
    /// <see cref="OnInput"/>, which is what keeps a suggestion list fetched from a server to one request
    /// per word rather than one per keystroke. It delays the callback alone: the text itself is tracked as
    /// it is typed, so the tag Enter commits is never a keystroke behind, and an emptying the component
    /// itself caused (a tag committed, the field cleared) is reported at once whatever the wait, a pending
    /// callback for text that is no longer there being dropped along with it. 0 means no wait.
    /// </summary>
    [Parameter] public int DebounceTime { get; set; }

    /// <summary>
    /// A hint rendered under the field, describing what is expected of it (the accepted format of a tag,
    /// how many of them are allowed). The input references it through its aria-describedby attribute, so
    /// it is announced along with the field rather than only being shown.
    /// </summary>
    [Parameter] public string? Description { get; set; }

    /// <summary>
    /// A custom template rendered in place of the <see cref="Description"/>, referenced by the input
    /// through its aria-describedby attribute just the same.
    /// </summary>
    [Parameter] public RenderFragment? DescriptionTemplate { get; set; }

    /// <summary>
    /// The format of the accessible label of the dismiss button of each tag, where {0} is the tag.
    /// The default is "Remove {0}".
    /// </summary>
    [Parameter] public string? DismissAriaLabelFormat { get; set; }

    /// <summary>
    /// Gets or sets the icon for the dismiss button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="DismissIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? DismissIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon for the dismiss button from the built-in Fluent UI icons.
    /// Defaults to Cancel when not set.
    /// </summary>
    [Parameter] public string? DismissIconName { get; set; }

    /// <summary>
    /// The title (tooltip) of the dismiss button of each tag. The default is "Remove".
    /// </summary>
    [Parameter] public string? DismissTitle { get; set; }

    /// <summary>
    /// Whether duplicate tags are allowed. Which tags count as duplicates of one another is decided by
    /// the <see cref="Comparison"/>.
    /// </summary>
    [Parameter] public bool Duplicates { get; set; }

    /// <summary>
    /// Lets a tag be corrected in place instead of having to be removed and typed again: double clicking
    /// a tag (or pressing Enter or F2 on the focused one) turns it into a little input, Enter commits the
    /// new text and Escape puts the old one back. The text goes through the very same trimming,
    /// transformation and validation as a tag being added; a correction those turn down is handed back in
    /// the still open input, caret at its end, rather than being thrown away with the chip snapping back.
    /// Committing an empty text removes the tag, and <see cref="OnEdit"/> can call the change off.
    /// </summary>
    [Parameter] public bool EditableTags { get; set; }

    /// <summary>
    /// The format of the accessible label of the little input that replaces a tag while it is being
    /// edited in place, where {0} is the tag. The default is "Edit {0}".
    /// </summary>
    [Parameter] public string? EditAriaLabelFormat { get; set; }

    /// <summary>
    /// The format of the message announced by screen readers when a tag is edited, where {0} is the tag
    /// as it now reads. The default is "{0} updated.". An empty string keeps the edit from being announced.
    /// </summary>
    [Parameter] public string? EditedAnnouncementFormat { get; set; }

    /// <summary>
    /// Sets the enterkeyhint html attribute of the input element, which decides the label a virtual keyboard
    /// draws on its return key. The key confirms a tag here, so <see cref="BitEnterKeyHint.Done"/> and
    /// <see cref="BitEnterKeyHint.Next"/> are the ones that describe it on a phone, where the generic "return"
    /// says nothing about what pressing it would do.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetEnterKeyHint))]
    public BitEnterKeyHint? EnterKeyHint { get; set; }

    /// <summary>
    /// The message shown under the field when the app itself rejected the tags (a server that refused them, a rule
    /// spanning two fields). Setting it marks the field invalid on its own - the same look and the same aria-invalid
    /// attribute <see cref="Invalid"/> gives it - and the message is referenced by the input through aria-describedby
    /// and announced by a live region the moment it shows up.
    /// </summary>
    /// <remarks>
    /// A field inside an <c>EditForm</c> already gets its messages from the cascading EditContext, which
    /// <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it is set - or
    /// the <c>ValidationMessage</c> component shows wherever the page puts it. It is about the tags as a whole: the
    /// sentence saying why the last tag typed was refused is the one <see cref="ShowInvalidMessage"/> shows, in the
    /// place of the description.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// The text a screen reader is given for a rejection that has no text of its own: an
    /// <see cref="ErrorMessageTemplate"/>, which is free to render anything at all, or the forced
    /// <see cref="Invalid"/> state. It is announced through the live region of the field the moment the rejection
    /// shows up - in place of the default "Invalid input" for a template, and only when it is set for the forced
    /// state, whose reason is usually explained (and announced) elsewhere - and the input references it through
    /// aria-describedby, so the same reason is read out on every later focus too. A plain <see cref="ErrorMessage"/>
    /// is its own text and never uses it.
    /// </summary>
    /// <remarks>
    /// Give it the reason the template shows, in the language of the page: it is compared as text, so a template
    /// switching to another reason is only announced again when this text switches along with it.
    /// </remarks>
    [Parameter] public string? ErrorMessageAriaLabel { get; set; }

    /// <summary>
    /// The custom content of the error message, which replaces the plain <see cref="ErrorMessage"/> text and marks
    /// the field invalid in the same way. It replaces the message for a screen reader as well: a template is free to
    /// render anything at all, so the live region announces <see cref="ErrorMessageAriaLabel"/> for it, or a bare
    /// "Invalid input" when that is not set.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ErrorMessageTemplate { get; set; }

    /// <summary>
    /// The sentence announced after each tag <see cref="CanRemoveTag"/> holds in place, which answers to
    /// one gesture fewer than the others and so is described by a sentence of its own. It defaults to the
    /// built-in one - unless <see cref="TagAriaDescription"/> is set, in which case it defaults to none at
    /// all: a sentence of yours is written for the tags that can be removed, and reading it after one that
    /// cannot would promise a removal that does nothing. An empty string keeps it from being rendered.
    /// </summary>
    [Parameter] public string? FixedTagAriaDescription { get; set; }

    /// <summary>
    /// The sentence that says why a tag was refused, for wording of your own and for localization. It
    /// receives the tag along with the rule that turned it down and returns the message the field
    /// announces - and draws under itself where <see cref="ShowInvalidMessage"/> is on. Returning
    /// <c>null</c> falls back to the built-in sentence, which names the limit the rule was built on
    /// ("at least 3 characters", "no more than 5 tags"); returning an empty string keeps that refusal
    /// silent and undrawn. An exception thrown out of it falls back to the built-in sentence as well.
    /// </summary>
    [Parameter] public Func<BitTagsInputInvalidArgs, string?>? GetInvalidMessage { get; set; }

    /// <summary>
    /// A function returning extra CSS classes for a single tag, which is what tells one chip apart from the
    /// next: the recipient that is not in the address book drawn in red, the tag that came from a saved
    /// filter drawn in grey. It receives the tag and is called for each of them on every render, so it
    /// should be a lookup rather than a computation. The classes are added to those of the component and to
    /// the <see cref="BitTagsInputClassStyles.Tag"/> of the <see cref="Classes"/>, which apply to every chip
    /// alike; use <see cref="TagTemplate"/> to change what is drawn inside a chip rather than the chip itself.
    /// </summary>
    [Parameter] public Func<string, string?>? GetTagClass { get; set; }

    /// <summary>
    /// How a tag is called wherever the component names it: the accessible name of its chip, of the dismiss
    /// button, of the reorder handle and of the inline edit, and the announcements it takes part in. It
    /// defaults to the tag itself, which is right as long as the chip reads as its value - and is exactly
    /// what a <see cref="TagTemplate"/> breaks, a chip drawing "Ada Lovelace" over the tag
    /// <c>ada@example.com</c> being announced by neither the one nor the other without this. Returning
    /// <c>null</c> falls back to the tag, an exception thrown out of it does the same, and it is called for
    /// every drawn tag on every render, so it should be a lookup rather than a computation.
    /// </summary>
    [Parameter] public Func<string, string?>? GetTagName { get; set; }

    /// <summary>
    /// A function returning extra inline CSS styles for a single tag, the exact counterpart of
    /// <see cref="GetTagClass"/> for the cases where a class of your own is more than is needed. It is
    /// appended after the <see cref="BitTagsInputClassStyles.Tag"/> and the
    /// <see cref="BitTagsInputClassStyles.FocusedTag"/> of the <see cref="Styles"/>, so it wins over both.
    /// </summary>
    [Parameter] public Func<string, string?>? GetTagStyle { get; set; }

    /// <summary>
    /// Sets the inputmode html attribute of the input element, which decides the virtual keyboard a phone
    /// opens over the field: <see cref="BitInputMode.Email"/> for a row of recipients,
    /// <see cref="BitInputMode.Numeric"/> for a list of codes. It changes nothing about what the field
    /// accepts - that is what <see cref="Pattern"/> and <see cref="Validator"/> are for - only about which
    /// keys the user is given to type it with.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetInputMode))]
    public BitInputMode? InputMode { get; set; }

    /// <summary>
    /// Marks the field as invalid without an <c>EditContext</c> having said so, giving it the same look and the same
    /// aria-invalid attribute a failed validation does. Setting <see cref="ErrorMessage"/> implies it. It says
    /// nothing more to a screen reader unless <see cref="ErrorMessageAriaLabel"/> gives it a reason to announce.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Invalid { get; set; }

    /// <summary>
    /// The format of the sentence a rejection is reported with, where {0} is the tag and {1} is why it was
    /// turned down - "it is already in the list", "a tag must be at least 3 characters" - so that a refusal
    /// is described rather than only signalled (WCAG 2.2, SC 3.3.1). The default is "{0} was not added. {1}".
    /// The sentence is announced by screen readers, and is what <see cref="ShowInvalidMessage"/> draws under
    /// the field. Set it to an empty string to keep a rejection from being announced;
    /// <see cref="GetInvalidMessage"/> is what rewrites the reason itself.
    /// </summary>
    [Parameter] public string? InvalidAnnouncementFormat { get; set; }

    /// <summary>
    /// The label displayed above the input.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? Label { get; set; }

    /// <summary>
    /// A custom template for the label.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? LabelTemplate { get; set; }

    /// <summary>
    /// The label of the chip that folds the tags back once <see cref="MaxDisplayedTags"/> unfolded them.
    /// The default is "Show less".
    /// </summary>
    [Parameter] public string? LessTagsText { get; set; }

    /// <summary>
    /// Draws a spinner at the end of the field, for the wait the field itself is the cause of: the
    /// suggestions being fetched for what is being typed, the tag being checked against a server before it
    /// is accepted. It is an indeterminate progressbar rather than a decoration, so a screen reader
    /// announces the wait instead of missing it, and it changes nothing about what the field accepts -
    /// a field that has to stop taking tags while it waits is one whose <see cref="BitInputBase{TValue}.ReadOnly"/> is on.
    /// </summary>
    [Parameter] public bool Loading { get; set; }

    /// <summary>
    /// The accessible name of that spinner, which is the whole of what a screen reader has to go on.
    /// The default is "Loading".
    /// </summary>
    [Parameter] public string? LoadingAriaLabel { get; set; }

    /// <summary>
    /// The number of tags drawn before the rest of them are folded away behind a chip that says how
    /// many are left, which is what keeps a field holding dozens of them from growing into a wall of
    /// chips. The chip unfolds the list and folds it back, so nothing is ever out of reach; the value
    /// itself is untouched, only how much of it is drawn. 0 means all of them.
    /// </summary>
    [Parameter] public int MaxDisplayedTags { get; set; }

    /// <summary>
    /// The maximum number of characters allowed for each individual tag. Text beyond it is truncated
    /// rather than rejected, both while typing and while pasting. 0 means no limit.
    /// </summary>
    [Parameter] public int MaxLength { get; set; }

    /// <summary>
    /// The number of values the suggestion list is allowed to offer at once. A catalogue of thousands of
    /// known values is thousands of elements written into the page and rebuilt on every keystroke, so
    /// beyond this ceiling only the values that hold what is being typed are offered, and only as many of
    /// them as it allows. What holds what is being typed is decided without regard to case, the way the
    /// browser's own filtering of the list decides it - the <see cref="Comparison"/> says when two tags
    /// are the same value, which is a different question. 0 means all of them, however many there are.
    /// </summary>
    [Parameter] public int MaxSuggestions { get; set; }

    /// <summary>
    /// The maximum number of tags allowed. Once it is reached, further tags are rejected with the
    /// <see cref="BitTagsInputInvalidReason.MaxTags"/> reason. 0 means no limit.
    /// </summary>
    [Parameter] public int MaxTags { get; set; }

    /// <summary>
    /// The minimum number of characters a tag has to hold to be accepted. Shorter ones are rejected with
    /// the <see cref="BitTagsInputInvalidReason.MinLength"/> reason. 0 means no limit.
    /// </summary>
    [Parameter] public int MinLength { get; set; }

    /// <summary>
    /// The format of the accessible label of that same chip, where {0} is how many tags are folded away.
    /// The default is "Show {0} more tags", since "+3" read out on its own says nothing about what
    /// pressing it would do.
    /// </summary>
    [Parameter] public string? MoreTagsAriaLabelFormat { get; set; }

    /// <summary>
    /// The format of the label of the chip that stands for the tags <see cref="MaxDisplayedTags"/> folded
    /// away, where {0} is how many of them there are. The default is "+{0}".
    /// </summary>
    [Parameter] public string? MoreTagsFormat { get; set; }

    /// <summary>
    /// The format of the message announced by screen readers when a tag is moved with
    /// <see cref="AllowReorder"/>, where {0} is the tag, {1} its new one based position and {2} the
    /// number of tags. The default is "{0} moved to position {1} of {2}.". An empty string keeps the
    /// move from being announced.
    /// </summary>
    [Parameter] public string? MovedAnnouncementFormat { get; set; }

    /// <summary>
    /// Stops the text left in the input from being committed as a tag when the field loses the focus,
    /// so that a tag is only ever added by a key the user pressed on purpose.
    /// </summary>
    [Parameter] public bool NoAddOnBlur { get; set; }

    /// <summary>
    /// Stops the Tab key from committing the text left in the input, leaving it to do nothing but move
    /// the focus to the next element, as it does everywhere else.
    /// </summary>
    [Parameter] public bool NoAddOnTab { get; set; }

    /// <summary>
    /// Stops the Backspace key from removing the last tag when the input is empty.
    /// </summary>
    [Parameter] public bool NoBackspaceRemove { get; set; }

    /// <summary>
    /// Whether the input should have no border.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool NoBorder { get; set; }

    /// <summary>
    /// Leaves the Escape key alone, so that it takes back neither the text being typed nor the tags the
    /// clear button would empty. It is what hands the key back to whatever surrounds the field - the modal
    /// the form sits in, the callout it was opened from - where dismissing that is what the user means by
    /// it, rather than emptying a field they can empty with its own button.
    /// </summary>
    [Parameter] public bool NoClearOnEscape { get; set; }

    /// <summary>
    /// Stops the field from marking a tag it refused. The mark is what makes a rejection visible to
    /// everyone rather than only to a screen reader: the field wears its invalid color until the user
    /// types again, and a tag refused as a duplicate marks the one already in the list that it collided
    /// with. Turn it off where the rejection is reported somewhere else entirely, through
    /// <see cref="OnInvalid"/>.
    /// </summary>
    [Parameter] public bool NoInvalidHighlight { get; set; }

    /// <summary>
    /// Keeps the leading and trailing whitespace of a tag instead of trimming it away.
    /// </summary>
    [Parameter] public bool NoTrim { get; set; }

    /// <summary>
    /// Callback for when one or more tags are added. Receives the list of all newly added tags.
    /// </summary>
    [Parameter] public EventCallback<IReadOnlyList<string>> OnAdd { get; set; }

    /// <summary>
    /// Callback invoked before a tag is added, carrying the tag every rule has already accepted. Set
    /// <c>args.Cancel = true</c> to call the add off - a confirmation, a check that lives on the server -
    /// or write to <c>args.Tag</c> to correct the text on its way in, which is what canonicalizes a value
    /// only the server knows the right spelling of. What the handler leaves there is what is added,
    /// announced and reported through <see cref="OnAdd"/>.
    /// </summary>
    [Parameter] public EventCallback<BitTagsInputBeforeArgs> OnBeforeAdd { get; set; }

    /// <summary>
    /// Callback invoked before every tag is removed at once, by the clear button, the Escape key or the
    /// <see cref="Clear"/> method, carrying the whole list that is about to go. Set
    /// <c>args.Cancel = true</c> to leave it as it is, which is what a confirmation is asked from.
    /// </summary>
    [Parameter] public EventCallback<BitTagsInputClearArgs> OnBeforeClear { get; set; }

    /// <summary>
    /// Callback invoked before a tag is removed. Set <c>args.Cancel = true</c> to cancel the remove.
    /// </summary>
    [Parameter] public EventCallback<BitTagsInputBeforeArgs> OnBeforeRemove { get; set; }

    /// <summary>
    /// Callback for when every tag is removed at once, by the clear button or by the
    /// <see cref="Clear"/> method. It receives the tags that were removed.
    /// </summary>
    [Parameter] public EventCallback<IReadOnlyList<string>> OnClear { get; set; }

    /// <summary>
    /// Callback invoked when an inline edit of a tag is about to be committed, carrying both the old and
    /// the new text. Set <c>args.Cancel = true</c> to leave the tag as it was.
    /// </summary>
    [Parameter] public EventCallback<BitTagsInputEditArgs> OnEdit { get; set; }

    /// <summary>
    /// Callback for when the input receives focus.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusIn { get; set; }

    /// <summary>
    /// Callback for when the input loses focus.
    /// </summary>
    [Parameter] public EventCallback<FocusEventArgs> OnFocusOut { get; set; }

    /// <summary>
    /// Callback for when the text of the input changes, which is what an external suggestion list is
    /// driven by. It receives the text the input holds after the separators and the
    /// <see cref="MaxLength"/> have been applied to it.
    /// </summary>
    [Parameter] public EventCallback<string> OnInput { get; set; }

    /// <summary>
    /// Callback for when a tag is rejected, carrying the tag along with the rule that rejected it: the
    /// duplicate check, the tag count, the length, the pattern or the validator. It is what turns a
    /// silent rejection into a visible one, a message or a shake of the field.
    /// </summary>
    [Parameter] public EventCallback<BitTagsInputInvalidArgs> OnInvalid { get; set; }

    /// <summary>
    /// Callback for when a key is pressed down on the input. It is invoked for every key, including the
    /// ones the component handles itself (Enter, Tab, Backspace and the separator characters).
    /// </summary>
    [Parameter] public EventCallback<KeyboardEventArgs> OnKeyDown { get; set; }

    /// <summary>
    /// Callback for when a tag is removed.
    /// </summary>
    [Parameter] public EventCallback<string> OnRemove { get; set; }

    /// <summary>
    /// Callback for when a tag is moved within the list with <see cref="AllowReorder"/>, carrying the
    /// tag along with the positions it left and took. The whole list is reported through the value as
    /// well; this is what tells which of the tags moved and where to, without diffing two lists.
    /// </summary>
    [Parameter] public EventCallback<BitTagsInputReorderArgs> OnReorder { get; set; }

    /// <summary>
    /// Callback for when a tag is clicked, carrying the tag that was clicked. It is what turns a chip into
    /// a way in to whatever it stands for - the card of the recipient, the filter the tag is built on -
    /// and it changes nothing about what the click already does, the tag still taking the focus so that
    /// the arrow keys carry on from it. The dismiss button is not a click on the tag, and neither is the
    /// second click of the double click that opens the inline edit.
    /// <br />
    /// The Enter key pressed on the focused chip does the very same thing, so what the pointer can reach
    /// the keyboard can too (WCAG 2.2, SC 2.1.1) - unless <see cref="EditableTags"/> has already claimed
    /// that key for the inline edit, the two being the same gesture and the correction the one a chip is
    /// expected to answer with. The sentence announced after each chip says which of the two it is.
    /// </summary>
    [Parameter] public EventCallback<string> OnTagClick { get; set; }

    /// <summary>
    /// Callback fired when a duplicate tag entry is attempted (and <see cref="Duplicates"/> is false).
    /// </summary>
    [Parameter] public EventCallback<string> OnTagExists { get; set; }

    /// <summary>
    /// A regular expression that every tag has to match to be accepted. Tags that do not match are
    /// rejected with the <see cref="BitTagsInputInvalidReason.Pattern"/> reason. An unusable expression
    /// is ignored rather than breaking the input.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetPattern))]
    public string? Pattern { get; set; }

    /// <summary>
    /// The format of the message announced by screen readers when a tag is picked up with its reorder
    /// handle, where {0} is the tag. The default is "{0} picked up. Select the tag whose place it should
    /// take, or press the handle again to put it back." - a lifted chip says nothing on its own, and the
    /// tap that would put it down is the one thing the user has to be told about. An empty string keeps
    /// the pick up from being announced.
    /// </summary>
    [Parameter] public string? PickedUpAnnouncementFormat { get; set; }

    /// <summary>
    /// The placeholder text of the input, shown while there is no tag in the list. Use
    /// <see cref="TagsPlaceholder"/> for the hint that should be shown once there are tags.
    /// </summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>
    /// A short text drawn at the start of the field, in front of the tags, which is not part of the
    /// value: the "to:" of a recipients field, the "#" of a hashtag one. It never reaches the value, but
    /// it is announced with the field - the input references it, along with the <see cref="Suffix"/> and
    /// the <see cref="Description"/> - so a reader is told what a sighted user reads inside the field.
    /// </summary>
    [Parameter] public string? Prefix { get; set; }

    /// <summary>
    /// A custom template drawn in place of the <see cref="Prefix"/>. Unlike the text, it is not announced
    /// with the field: markup of your own is as likely to be an icon or a badge as a word, so what it
    /// means has to be in the <see cref="Label"/> where it means anything at all.
    /// </summary>
    [Parameter] public RenderFragment? PrefixTemplate { get; set; }

    /// <summary>
    /// The format of the message announced by screen readers when a tag that was picked up is put back
    /// where it came from, where {0} is the tag. The default is "{0} put back.". An empty string keeps it
    /// from being announced.
    /// </summary>
    [Parameter] public string? PutBackAnnouncementFormat { get; set; }

    /// <summary>
    /// The format of the message announced by screen readers when a tag is removed, where {0} is the tag.
    /// The default is "{0} removed.". Set it to an empty string to keep the removal from being announced.
    /// </summary>
    [Parameter] public string? RemovedAnnouncementFormat { get; set; }

    /// <summary>
    /// The format of the accessible label of the reorder handle of each tag, where {0} is the tag. The
    /// default is "Move {0}". The handle is a toggle: the one belonging to the tag that is currently
    /// picked up says so through its pressed state rather than through a label of its own.
    /// </summary>
    [Parameter] public string? ReorderAriaLabelFormat { get; set; }

    /// <summary>
    /// The format of the accessible label the reorder handles of the other tags take while one tag is
    /// picked up, where {0} is the tag being carried - what pressing them would do is no longer to move
    /// the tag they belong to but to put that one down in its place. The default is "Move {0} here".
    /// </summary>
    [Parameter] public string? ReorderDropAriaLabelFormat { get; set; }

    /// <summary>
    /// Gets or sets the icon of the reorder handle using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="ReorderIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? ReorderIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the reorder handle from the built-in Fluent UI icons.
    /// Defaults to GripperBarVertical when not set.
    /// </summary>
    [Parameter] public string? ReorderIconName { get; set; }

    /// <summary>
    /// The title (tooltip) of the reorder handle of each tag. The default is "Move".
    /// </summary>
    [Parameter] public string? ReorderTitle { get; set; }

    /// <summary>
    /// Turns the <see cref="Suggestions"/> from a convenience into the whole of what the field accepts:
    /// a tag that is not one of them is rejected with the
    /// <see cref="BitTagsInputInvalidReason.NotSuggested"/> reason, which is what a datalist on its own
    /// cannot do, since it suggests rather than restricts. The <see cref="Comparison"/> decides what
    /// counts as one of the suggestions, and no suggestions at all means nothing is accepted.
    /// </summary>
    [Parameter] public bool RestrictToSuggestions { get; set; }

    /// <summary>
    /// The character(s) that turn the typed text into a tag on top of the Enter key, which is the only
    /// one there is by default. Typing one of them commits whatever stands before it and the character
    /// itself never reaches the input, and the very same separators split a pasted list into a tag each.
    /// A pasted text holding line breaks is joined over the first separator before it is split, so a
    /// column copied out of a spreadsheet arrives as a row of tags rather than as a single run-on one.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetSeparators))]
    public IEnumerable<string>? Separators { get; set; }

    /// <summary>
    /// Whether to render a button that removes every tag at once. It is not rendered while the component
    /// is read-only, disabled, empty or left holding nothing but the tags <see cref="CanRemoveTag"/> pins
    /// in place, and it stays out of the tab order, the Escape key pressed on the input being its keyboard
    /// equivalent.
    /// </summary>
    [Parameter] public bool ShowClearButton { get; set; }

    /// <summary>
    /// Whether to render the number of tags under the field, next to the <see cref="Description"/>,
    /// as a plain count or as "count / <see cref="MaxTags"/>" when there is a ceiling to reach. It is
    /// drawn rather than announced, the list of tags itself being what a screen reader counts.
    /// </summary>
    [Parameter] public bool ShowCounter { get; set; }

    /// <summary>
    /// Draws the sentence saying why the last tag was refused under the field, in the invalid color, where
    /// the <see cref="Description"/> would otherwise stand - so that the refusal is read rather than only
    /// seen as a red rule (WCAG 2.2, SC 1.4.1 and SC 3.3.1). It is the very sentence a screen reader is
    /// given, which <see cref="InvalidAnnouncementFormat"/> and <see cref="GetInvalidMessage"/> write, and
    /// it stands until the next keystroke answers it, exactly as the mark on the field does.
    /// </summary>
    [Parameter] public bool ShowInvalidMessage { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations or
    /// those of any other validator of the form - under the field, where <see cref="ErrorMessage"/> goes, so an
    /// <c>EditForm</c> needs no <c>ValidationMessage</c> component beside the field. The input references them
    /// through aria-describedby, so they are read out whenever it takes the focus.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> or <see cref="ErrorMessageTemplate"/> of the app's own wins the place while it
    /// is set. Unlike an ErrorMessage, the messages are not announced through the live region: a submit validates
    /// every field of the form at once, and a message from each of them read out in a row would bury the form under
    /// its own errors - the field that takes the focus says what is wrong with it. A field that validates nothing
    /// (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// The size of the tags input.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-TagsInput-*</c> size variables (font sizes, min heights, paddings,
    /// gap, icon size); left unset, the tags input is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Sets the spellcheck html attribute of the input element. It is off by default, a tag being a value
    /// rather than a sentence - an identifier, a code or a hashtag underlined in red says only that the
    /// dictionary has not heard of it. Turn it on for a field that collects words of a natural language.
    /// </summary>
    [Parameter] public bool? SpellCheck { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the component.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitTagsInputClassStyles? Styles { get; set; }

    /// <summary>
    /// A short text drawn at the end of the field, after everything else, which is not part of the value:
    /// the unit of a list of measurements. Like the <see cref="Prefix"/> it is announced with the field,
    /// the input referencing it, so a reader is told what a sighted user reads inside the field.
    /// </summary>
    [Parameter] public string? Suffix { get; set; }

    /// <summary>
    /// A custom template drawn in place of the <see cref="Suffix"/>, which like the
    /// <see cref="PrefixTemplate"/> is not announced with the field.
    /// </summary>
    [Parameter] public RenderFragment? SuffixTemplate { get; set; }

    /// <summary>
    /// The values offered to the user while typing, through the suggestion list the browser itself
    /// renders for a datalist. Picking one fills the input with it, from where the usual Enter (or a
    /// separator) turns it into a tag, so every validation rule still applies to it. The values already
    /// in the list are left out of the suggestions unless <see cref="Duplicates"/> allows them back in,
    /// and so are all of them once the <see cref="MaxTags"/> ceiling leaves nothing to add. A datalist
    /// suggests rather than restricts; <see cref="RestrictToSuggestions"/> is what makes these values
    /// the only ones the field accepts.
    /// </summary>
    [Parameter] public IEnumerable<string>? Suggestions { get; set; }

    /// <summary>
    /// The sentence announced after each tag, telling what the keyboard can do with the one that has
    /// just been reached - which is the only way those gestures are ever discovered, a chip looking
    /// like nothing but a word. It defaults to a sentence built from what the component was actually
    /// given (the inline edit, the reordering), and is left out entirely when neither is on, so that a
    /// plain list of chips is not read out with instructions it has no use for. An empty string keeps
    /// it from being rendered at all. The tags <see cref="CanRemoveTag"/> holds in place are described by
    /// <see cref="FixedTagAriaDescription"/> instead.
    /// </summary>
    [Parameter] public string? TagAriaDescription { get; set; }

    /// <summary>
    /// The format of the sentence describing the input, where {0} is how many tags the list already holds
    /// and {1} the <see cref="MaxTags"/> ceiling (0 when there is none). The default is "{0} tags." - or
    /// "{0} of {1} tags." where there is a ceiling - and it is referenced by the input rather than
    /// announced, so it is read when the field is reached and never while it is being typed into: a reader
    /// landing in a field that already holds three tags is otherwise told only that it is empty, the chips
    /// sitting away from the caret. Set it to an empty string to leave it out.
    /// </summary>
    [Parameter] public string? TagCountAriaDescriptionFormat { get; set; }

    /// <summary>
    /// The accessible name of the list the tags form, which is what a screen reader announces before
    /// walking through them ("Tags, list, 3 items"). The default is "Tags".
    /// </summary>
    [Parameter] public string? TagsAriaLabel { get; set; }

    /// <summary>
    /// The placeholder text of the input shown once there is at least one tag in the list, where the
    /// <see cref="Placeholder"/> would otherwise be replaced by nothing at all. It is what keeps the
    /// invitation to add another tag visible ("add another...").
    /// </summary>
    [Parameter] public string? TagsPlaceholder { get; set; }

    /// <summary>
    /// A custom template for rendering each tag.
    /// </summary>
    [Parameter] public RenderFragment<string>? TagTemplate { get; set; }

    /// <summary>
    /// How much of the <see cref="Color"/> the tags are painted with: <see cref="BitVariant.Fill"/> (the
    /// default) fills each chip with it, the same way a <see cref="BitTag"/> is filled, <see cref="BitVariant.Outline"/>
    /// leaves the chip unfilled and draws the color as its rule and its text, and <see cref="BitVariant.Text"/>
    /// keeps only the text in it, for a field whose tags should not outweigh the field around them. It is
    /// independent of the <see cref="Variant"/>, which is about the frame of the field rather than the tags in it.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitVariant? TagVariant { get; set; }

    /// <summary>
    /// How long, in milliseconds, <see cref="OnInput"/> waits between two raises while the typing goes on,
    /// for a suggestion list that should keep up with the word rather than only answer once it is finished.
    /// <see cref="DebounceTime"/> wins over it when both are set. 0 means no limit.
    /// </summary>
    [Parameter] public int ThrottleTime { get; set; }

    /// <summary>
    /// A function applied to the text of a tag before anything else is done with it, which is what
    /// normalizes the tags of a list that has to stay consistent: lower casing them, stripping a leading
    /// "#", collapsing the inner whitespace. It runs before the length, pattern, validator and duplicate
    /// checks, so all of them see the normalized text, and it is the normalized text that is added.
    /// An exception thrown out of it leaves the text untouched rather than breaking the input.
    /// </summary>
    [Parameter] public Func<string, string>? Transformer { get; set; }

    /// <summary>
    /// A predicate every tag has to satisfy to be accepted, for the rules a regular expression cannot
    /// express (a lookup in a list of allowed values, a checksum, a length that depends on the other
    /// tags). Returning false rejects the tag with the
    /// <see cref="BitTagsInputInvalidReason.Validator"/> reason.
    /// </summary>
    [Parameter] public Func<string, bool>? Validator { get; set; }

    /// <summary>
    /// The visual variant of the field, which decides how much of the frame around it is painted:
    /// an outline (the default), a filled surface, or only an underline.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitVariant? Variant { get; set; }



    /// <summary>
    /// Adds a tag to the list exactly as typing it and pressing Enter does: the trimming, the
    /// <see cref="Transformer"/>, every validation rule and the OnBeforeAdd/OnAdd/OnInvalid callbacks
    /// all included. It does nothing while the component is disabled or read-only.
    /// </summary>
    public Task AddTagAsync(string tag) => AddTagsAsync([tag]);

    /// <summary>
    /// Adds several tags at once, exactly as pasting a separated list of them does. Each of them goes
    /// through the very same normalization and validation, so the ones that are rejected are reported
    /// through <see cref="OnInvalid"/> while the rest are still added. It does nothing while the
    /// component is disabled or read-only, nor when <paramref name="tags"/> is null.
    /// </summary>
    public Task AddTagsAsync(IEnumerable<string> tags)
    {
        // A null list is no tags to add, not an exception (a component never throws).
        if (tags is null) return Task.CompletedTask;

        return InvokeAsync(async () =>
        {
            if (Disabled || ReadOnly) return;

            await TryAddTags([.. tags]);

            // Unlike the event handlers, this call does not arrive through the renderer, so nothing
            // re-renders the component on its own.
            StateHasChanged();
        });
    }

    /// <summary>
    /// Removes the first tag equal to <paramref name="tag"/> (per the <see cref="Comparison"/>), exactly
    /// as its dismiss button does. It does nothing while the component is disabled or read-only, and it
    /// takes the tag off whatever <see cref="CanRemoveTag"/> says, that predicate being what the user may
    /// do rather than what the consumer may.
    /// </summary>
    public Task RemoveTagAsync(string tag)
    {
        return InvokeAsync(async () =>
        {
            if (Disabled || ReadOnly) return;

            var index = GetTags().FindIndex(t => string.Equals(t, tag, Comparison));
            if (index < 0) return;

            await RemoveTagAt(index, force: true);

            StateHasChanged();
        });
    }

    /// <summary>
    /// Removes the tag sitting at <paramref name="index"/>, doing nothing when there is none there or
    /// while the component is disabled or read-only. Like <see cref="RemoveTagAsync"/> it names a tag
    /// outright, so <see cref="CanRemoveTag"/> does not hold it back.
    /// </summary>
    public Task RemoveTagAtAsync(int index)
    {
        return InvokeAsync(async () =>
        {
            if (Disabled || ReadOnly) return;

            await RemoveTagAt(index, force: true);

            StateHasChanged();
        });
    }

    /// <summary>
    /// Moves the tag sitting at <paramref name="from"/> to <paramref name="to"/>, exactly as dragging it
    /// there or walking it with Alt and the arrow keys does, raising <see cref="OnReorder"/> along with
    /// it. It does nothing when either position is outside the list, when the two are the same, or while
    /// the component is disabled or read-only. Unlike the gestures, it does not require
    /// <see cref="AllowReorder"/>: the parameter is what offers the reordering to the user, while this
    /// is the consumer reordering the list itself.
    /// </summary>
    public Task MoveTagAsync(int from, int to)
    {
        return InvokeAsync(async () =>
        {
            if (Disabled || ReadOnly) return;

            await MoveTag(from, to);

            StateHasChanged();
        });
    }

    /// <summary>
    /// Sets the text of the input, which is what fills the field from a suggestion list of your own
    /// driven by <see cref="OnInput"/> - and what empties it again once the pick has been turned into a
    /// tag. The <see cref="MaxLength"/> is applied to it, and <see cref="OnInput"/> is raised with the
    /// text that was kept, exactly as typing it would. It does nothing while the component is disabled
    /// or read-only.
    /// </summary>
    public Task SetInputTextAsync(string? text)
    {
        return InvokeAsync(async () =>
        {
            if (Disabled || ReadOnly) return;

            _inputText = text ?? string.Empty;

            if (MaxLength > 0 && _inputText.Length > MaxLength)
            {
                _inputText = _inputText[..MaxLength];
            }

            StateHasChanged();

            await RaiseOnInput(immediate: true);
        });
    }

    /// <summary>
    /// Opens the inline edit of the tag sitting at <paramref name="index"/>, exactly as double clicking
    /// it does. It does nothing when there is no tag there, when <see cref="EditableTags"/> is off, or
    /// while the component is disabled or read-only.
    /// </summary>
    public Task EditTagAsync(int index)
    {
        return InvokeAsync(() =>
        {
            StartEdit(index);

            StateHasChanged();
        });
    }

    /// <summary>
    /// Removes all tags along with the text left in the input, and raises <see cref="OnClear"/> with the
    /// tags that were removed. It does nothing while the component is disabled or read-only. The tags
    /// <see cref="CanRemoveTag"/> holds in place stay where they are and are left out of what is reported:
    /// clearing empties the field of everything it can be emptied of.
    /// </summary>
    public Task Clear() => InvokeAsync(async () =>
    {
        if (Disabled || ReadOnly) return;

        ClearInvalid();

        var all = GetTags();

        // Clearing empties the field of everything it can be emptied of: the tags CanRemoveTag holds in
        // place are as fixed here as they are under their missing dismiss button, and what is reported -
        // to OnBeforeClear, to OnClear and to the screen reader - is what actually goes.
        var removed = CanRemoveTag is null ? all : [.. all.Where(CanRemove)];
        var kept = CanRemoveTag is null ? [] : all.Where(t => CanRemove(t) is false).ToList();

        if (OnBeforeClear.HasDelegate)
        {
            var args = new BitTagsInputClearArgs { Tags = removed };
            await OnBeforeClear.InvokeAsync(args);
            if (args.Cancel) return;
        }

        await ClearInputText();

        _focusedTagIndex = -1;
        _tagsExpanded = false;
        _editingTagIndex = -1;
        _draggingTagIndex = -1;
        _dragOverTagIndex = -1;

        SetPickedUpTag(-1);

        // A field that is already empty has nothing to report: setting the value again would otherwise
        // mark the form dirty and raise a change for a list that did not change.
        if (removed.Count > 0)
        {
            await SetTagsAsync(kept.Count > 0 ? kept : null);
        }
        else if (CurrentValue is not null && kept.Count == 0)
        {
            await SetTagsAsync(null);
        }

        StateHasChanged();

        if (removed.Count > 0)
        {
            Announce(ClearedAnnouncementFormat ?? "{0} tags removed.", removed.Count);

            await OnClear.InvokeAsync(removed);
        }
    });



    protected override string RootElementClass => "bit-tgi";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Variant switch
        {
            BitVariant.Fill => "bit-tgi-fil",
            BitVariant.Outline => "bit-tgi-otl",
            BitVariant.Text => "bit-tgi-txt",
            _ => "bit-tgi-otl"
        });

        parts.Add(TagVariant switch
        {
            BitVariant.Fill => "bit-tgi-tgf",
            BitVariant.Outline => "bit-tgi-tgo",
            BitVariant.Text => "bit-tgi-tgt",
            _ => "bit-tgi-tgf"
        });

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-TagsInput-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-tgi"));

        parts.Add(BitCssClasses.Size(Size, "bit-tgi"));

        parts.Add(NoBorder, "bit-tgi-nbd");

        parts.Add(ReadOnly, "bit-tgi-rdl");

        // The rejection stands until the user does something about it, so it is a class of the field
        // rather than a flash: a mark that has already gone by the time the eye reaches the field says
        // no more than no mark at all.
        parts.Add(_invalidReason != BitTagsInputInvalidReason.None, "bit-tgi-rjd");

        parts.Add(Disabled is false && Required && (Label.HasValue() || LabelTemplate is not null), "bit-tgi-req");

        if (_hasFocus)
        {
            parts.Add($"bit-tgi-fcs {Classes?.Focused}");
        }

        // While a tag is carried, every other chip is a place to put it down, which is what the field says
        // through this class rather than through a style on each of them.
        parts.Add(_pickedUpTagIndex >= 0, "bit-tgi-pck");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
        if (_hasFocus)
        {
            parts.Add(Styles?.Focused);
        }
    }

    protected override async Task OnInitializedAsync()
    {
        SetDefaultValue();

        _dotnetObj = DotNetObjectReference.Create(this);

        await base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // The live region of the error is only rendered for a field that is wired to say something through it - one whose
        // ErrorMessage, ErrorMessageTemplate or ErrorMessageAriaLabel is written at all, even as a null for now - so a form
        // full of plain ones does not carry an empty region per field. A label a BitParams hands down is not written by the
        // markup, yet it is said out of the region the moment Invalid turns on, so holding one wires it too. Once there the
        // region stays, since it has to be on the page before the text meant to be announced out of it.
        // A text a BitParams hands down before there is a region is held back until the region is on the page.
        _hasLiveRegion = _hasLiveRegion
                         || HasNotBeenSet(nameof(ErrorMessage)) is false
                         || HasNotBeenSet(nameof(ErrorMessageTemplate)) is false
                         || HasNotBeenSet(nameof(ErrorMessageAriaLabel)) is false
                         || HoldLiveText(LiveErrorText)
                         || ErrorMessageAriaLabel.HasValue();

        base.OnParametersSet();

        // A list the parent replaced from code has moved the tags out from under every index the field
        // was keeping: the tag that was picked up, and the one a refused duplicate collided with, would
        // otherwise stay marked on whatever chip now stands where they were.
        if (IsKnownValue() is false)
        {
            _knownTags = CurrentValue is null ? null : [.. CurrentValue];

            SetPickedUpTag(-1);
            ClearInvalid();
        }

        PutDownStalePickUp();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            try
            {
                await _js.BitTagsInputSetup(InputElement, dotnetObj: _dotnetObj);

                // The chips answer to keys the browser acts on long before the .NET side is reached
                // (Home scrolls the page, Alt with an arrow leaves it altogether), which one listener
                // on the root holds back for all of them.
                await _js.BitTagsInputSetupTags(RootElement);
            }
            catch { } // JS is unavailable (e.g. a prerender or a disconnected circuit); the keys still work, only with their browser default side effects.

            if (AutoFocus && Disabled is false)
            {
                await InputElement.FocusAsync();
            }
        }

        // The three requests are exclusive by construction (each of the members that arms one clears the
        // other two), and all of them are cleared here whichever one is honored, so that a request left
        // over from a render that never happened cannot steal the focus later on.
        var focusEdit = _pendingFocusEdit;
        var focusInput = _pendingFocusInput;
        var focusTagIndex = _pendingFocusTagIndex;

        _pendingFocusEdit = false;
        _pendingFocusInput = false;
        _pendingFocusTagIndex = -1;

        try
        {
            if (focusEdit)
            {
                // The little input needs the very same Enter and IME handling as the main one: without
                // it, confirming a correction inside an EditForm submits the form, and the Enter that
                // picks a candidate out of an input method window commits the tag half way through a word.
                try
                {
                    await _js.BitTagsInputSetup(_editInputRef, isEdit: true);
                }
                catch { }

                await _editInputRef.FocusAsync();

                // The whole text of a fresh edit is selected so that the correction can simply be typed over, which
                // is what an inline rename does everywhere else. The browser does it as this focus comes in
                // (data-bit-select-focus): a select() sent after it would land on the first letters typed.
                if (_selectsEditOnFocus is false)
                {
                    // A correction that was handed back is carried on with rather than retyped - a tag
                    // refused for being too short is fixed by adding to it - so the caret goes to the end
                    // of it. A selectionStart past the selectionEnd carries that one along with it.
                    await _js.BitUtilsSetProperty(_editInputRef, "selectionStart", _editText.Length);
                }
            }
            else if (focusInput)
            {
                await InputElement.FocusAsync();
            }
            else if (focusTagIndex >= 0 && focusTagIndex < _tagRefs.Length)
            {
                await _tagRefs[focusTagIndex].FocusAsync();
            }
        }
        catch { } // the element is gone or JS is unavailable; the focus simply stays where it is.
    }

    protected override bool TryParseValueFromString(string? value, out ICollection<string>? result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        // The string form of the value is the tags joined by the first separator (a comma when none is
        // configured), so parsing it back has to split on the very same one.
        var separator = _separators.Length > 0 ? _separators[0] : ",";

        result = value?.Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        parsingErrorMessage = null;
        return true;
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        // A debounced OnInput still on the clock would otherwise run against a component that is no
        // longer there, for text that is no longer anywhere.
        _rateLimiter?.Reset();

        _dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }

    protected override string? FormatValueAsString(ICollection<string>? value)
    {
        var separator = _separators.Length > 0 ? _separators[0] : ",";

        return value is not null ? string.Join(separator, value) : null;
    }



    internal void OnSetInputMode()
    {
        _inputMode = InputMode.ToHtmlValue();
    }

    internal void OnSetEnterKeyHint()
    {
        _enterKeyHint = EnterKeyHint.ToHtmlValue();
    }

    internal void OnSetSeparators()
    {
        // Only the empty string is dropped, not the whitespace: a single space is a perfectly ordinary
        // separator (a field of words), and so is a tab or a comma followed by one.
        _separators = Separators is null ? _emptySeparators : [.. Separators.Where(s => string.IsNullOrEmpty(s) is false)];

        // Hand-written rather than serialized: the payload is a flat array of strings, and the reflection
        // based serializer would otherwise drag a trimming and an AOT warning into the whole library.
        _separatorsJson = _separators.Length > 0
            ? $"[{string.Join(',', _separators.Select(EncodeJsonString))}]"
            : null;
    }

    /// <summary>
    /// Renders a separator as a JSON string literal for the data attribute the script side reads.
    /// </summary>
    private static string EncodeJsonString(string value)
    {
        var sb = new System.Text.StringBuilder(value.Length + 2);

        sb.Append('"');

        foreach (var c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    // Control characters have no literal form of their own in JSON, and everything
                    // above them is left as is so that a non-Latin separator survives untouched.
                    if (c < ' ')
                    {
                        sb.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }

        sb.Append('"');

        return sb.ToString();
    }

    internal void OnSetPattern()
    {
        if (Pattern.HasNoValue())
        {
            _patternRegex = null;
            return;
        }

        try
        {
            // The timeout keeps a pathological expression from hanging the render loop of the whole
            // circuit; a tag whose match times out is treated as one that does not match.
            _patternRegex = new Regex(Pattern!, RegexOptions.None, TimeSpan.FromSeconds(1));
        }
        catch
        {
            _patternRegex = null;
        }
    }

    private List<string> GetTags() => CurrentValue is null ? [] : [.. CurrentValue];

    /// <summary>
    /// Hands a new list to the binding, remembering it first: the parent can render the field again from
    /// inside the ValueChanged it is told through, and that render must recognize the list as the field's
    /// own rather than as one the parent replaced. A binding that cannot take the value keeps the old one,
    /// which is the one that stays known.
    /// </summary>
    private async Task SetTagsAsync(ICollection<string>? tags)
    {
        if (InvalidValueBinding() is false)
        {
            _knownTags = tags is null ? null : [.. tags];
        }

        await SetCurrentValueAsync(tags);
    }

    /// <summary>
    /// Whether the value holds the very tags the field last knew of - an empty list and none at all being
    /// the same thing, since the field itself hands back null for a list it emptied.
    /// </summary>
    private bool IsKnownValue()
    {
        var count = CurrentValue?.Count ?? 0;

        if (count != (_knownTags?.Length ?? 0)) return false;

        return count == 0 || CurrentValue!.SequenceEqual(_knownTags!, StringComparer.Ordinal);
    }

    /// <summary>
    /// Puts down a tag that was picked up with its handle and has nowhere left to land - because the fold
    /// has closed over it, because only one chip is left and so no handle is drawn, or because the field
    /// no longer offers the reordering at all: a chip that is lifted with nowhere to land is only a chip
    /// drawn askew, and a field wearing the carrying state with no handle left to end it is stuck in it.
    /// </summary>
    private void PutDownStalePickUp()
    {
        if (_pickedUpTagIndex < 0) return;

        var displayed = GetDisplayedTagCount();

        if (_pickedUpTagIndex < displayed && displayed > 1 && Disabled is false && ReadOnly is false && AllowReorder) return;

        SetPickedUpTag(-1);
    }

    /// <summary>
    /// The values the datalist offers: the <see cref="Suggestions"/> minus the ones that are already in
    /// the list, since offering a value that would only be refused as a duplicate is a dead end - and
    /// none at all once the ceiling is reached, where every one of them would be refused.
    /// </summary>
    private List<string> GetSuggestions()
    {
        if (Suggestions is null) return [];

        if (MaxTags > 0 && (CurrentValue?.Count ?? 0) >= MaxTags) return [];

        var suggestions = Suggestions.Where(s => s.HasValue());

        if (Duplicates is false && CurrentValue is not null && CurrentValue.Count > 0)
        {
            // A set rather than a scan of the list per suggestion: both of them are drawn on every
            // render, and the product of the two is what a long list of either would otherwise cost.
            var tags = new HashSet<string>(CurrentValue, StringComparer.FromComparison(Comparison));

            suggestions = suggestions.Where(s => tags.Contains(s) is false);
        }

        if (MaxSuggestions > 0)
        {
            // Narrowed by what is being typed before it is cut down, so that the values that are kept are
            // the ones that could still be picked rather than the first few of the alphabet. The browser
            // filters the list it is handed all over again, which is why narrowing it here changes nothing
            // about what is actually offered - only about how much of it was written into the page.
            // That is only true while the two agree on what a match is, though, and the browser matches
            // without regard to case: narrowing with the Comparison would drop France for a user typing
            // "fra" and leave the ceiling offering nothing at all. The Comparison says when two tags are
            // the same value, which is a different question from which values are worth offering.
            if (_inputText.Length > 0)
            {
                suggestions = suggestions.Where(s => s.Contains(_inputText, StringComparison.OrdinalIgnoreCase));
            }

            suggestions = suggestions.Take(MaxSuggestions);
        }

        return [.. suggestions];
    }

    /// <summary>
    /// How many of the tags are actually drawn: all of them unless <see cref="MaxDisplayedTags"/> folded
    /// the rest away and the chip standing for them has not been used to unfold the list.
    /// </summary>
    private int GetDisplayedTagCount()
    {
        var count = CurrentValue?.Count ?? 0;

        if (MaxDisplayedTags <= 0 || _tagsExpanded || count <= MaxDisplayedTags) return count;

        return MaxDisplayedTags;
    }

    /// <summary>
    /// The sentence announced after each tag: the one the consumer gave, or one built from the gestures
    /// the component was actually given, since instructions for something that is off would be noise.
    /// </summary>
    private string? GetTagAriaDescription(bool removable)
    {
        if (removable is false && FixedTagAriaDescription is not null) return FixedTagAriaDescription.HasValue() ? FixedTagAriaDescription : null;

        // A sentence of the consumer is written for the tags that can be removed: read after a tag that
        // cannot, it would promise a removal that does nothing, so such a tag is told nothing instead.
        if (TagAriaDescription is not null) return TagAriaDescription.HasValue() && removable ? TagAriaDescription : null;

        if (Disabled) return null;

        // The one thing a chip of a read-only field still answers to is the click, whose keyboard
        // equivalent is the Enter key; there is nothing there to edit, to remove or to move.
        if (ReadOnly) return OnTagClick.HasDelegate ? "Press Enter to open." : null;

        // The Enter key opens the inline edit where there is one and stands for the click on the chip
        // otherwise, so it is named once and always for what it actually does.
        var enter = EditableTags ? "Enter to edit" : OnTagClick.HasDelegate ? "Enter to open" : null;

        if (removable)
        {
            return (enter, AllowReorder) switch
            {
                (not null, true) => $"Press {enter}, Delete to remove, or Alt with the arrow keys to move.",
                (not null, false) => $"Press {enter}, or Delete to remove.",
                (null, true) => "Press Alt with the arrow keys to move, or Delete to remove.",
                _ => null
            };
        }

        // A tag CanRemoveTag holds in place answers to everything but the removal, so it is promised
        // everything but the removal - and said to be locked even where it answers to nothing else, since
        // a chip with no dismiss button next to chips that have one is otherwise only a missing button.
        return (enter, AllowReorder) switch
        {
            (not null, true) => $"This tag cannot be removed. Press {enter} it, or Alt with the arrow keys to move it.",
            (not null, false) => $"This tag cannot be removed. Press {enter} it.",
            (null, true) => "This tag cannot be removed. Press Alt with the arrow keys to move it.",
            _ => "This tag cannot be removed."
        };
    }

    /// <summary>
    /// The sentence describing the input: how many tags the list already holds, and how many it may hold.
    /// It is referenced by the input rather than announced, so a reader hears it on arriving in a field
    /// that is not empty - the chips sit away from the caret, and nothing else there says they exist.
    /// </summary>
    private string? GetTagCountDescription(int count)
    {
        if (count == 0) return null;

        var format = TagCountAriaDescriptionFormat ?? (MaxTags > 0 ? "{0} of {1} tags." : "{0} tags.");

        if (format.HasNoValue()) return null;

        try
        {
            return string.Format(System.Globalization.CultureInfo.CurrentCulture, format, count, MaxTags);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private string GetMoreTagsText(int hidden)
    {
        return Format(MoreTagsFormat ?? BitStrings.Current.MoreTagsFormat, hidden.ToString(System.Globalization.CultureInfo.CurrentCulture));
    }

    private string GetMoreTagsAriaLabel(int hidden)
    {
        return Format(MoreTagsAriaLabelFormat ?? BitStrings.Current.ShowMoreTagsFormat, hidden.ToString(System.Globalization.CultureInfo.CurrentCulture));
    }

    // Whether a plain Escape on the input acts at all: it takes back the text being typed while there is any.
    private bool HandlesEscape => Disabled is false && ReadOnly is false && NoClearOnEscape is false;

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

    // Whether a plain Escape with nothing typed clears the tags, the one rule HandleOnKeyDown and EscapeClaim both
    // go by: only where the clear button it stands in for is drawn, and never for a value bound one way, which
    // refuses the list that is left. The render passes the HasRemovableTag it has already worked out for the
    // button, so the consumer's CanRemoveTag is not run over every tag a second time.
    private bool ClearsOnEscape(bool hasRemovableTag) => HandlesEscape
                                                         && ShowClearButton
                                                         && hasRemovableTag
                                                         && InvalidValueBinding() is false;

    // When HandleOnKeyDown acts on Escape, written onto the input for Utils.claimEscape: read off the same state
    // it decides on - the text being typed, which it takes back first, or else the tags it clears.
    private string? EscapeClaim(bool hasRemovableTag) => HandlesEscape && (_inputText.Length > 0 || ClearsOnEscape(hasRemovableTag))
                                                            ? "claim"
                                                            : null;

    /// <summary>
    /// Whether the clear button would have anything to take off the field: every tag, unless
    /// <see cref="CanRemoveTag"/> holds some of them in place - and none at all where it holds all of
    /// them, a button that empties nothing being a button that does nothing.
    /// </summary>
    private bool HasRemovableTag()
    {
        if (CurrentValue is null || CurrentValue.Count == 0) return false;

        if (CanRemoveTag is null) return true;

        return CurrentValue.Any(CanRemove);
    }

    /// <summary>
    /// Whether the user is allowed to take <paramref name="tag"/> off the list. A predicate of the consumer
    /// that throws leaves the tag removable: a tag nobody can ever take off is worse than one that can.
    /// </summary>
    private bool CanRemove(string tag)
    {
        if (CanRemoveTag is null) return true;

        try
        {
            return CanRemoveTag(tag);
        }
        catch
        {
            return true;
        }
    }

    private string? GetPlaceholder()
    {
        return CurrentValue is null || CurrentValue.Count == 0 ? Placeholder : TagsPlaceholder;
    }

    /// <summary>
    /// The aria-labelledby of the input: the label of the component where it has one, and otherwise
    /// whatever the consumer wrote through <see cref="BitInputBase{TValue}.InputHtmlAttributes"/> - a field named by
    /// a heading of its own, most of the time. Merged rather than written over, since an attribute
    /// rendered after the splatted ones replaces them even when what it holds is nothing at all.
    /// </summary>
    private string? GetLabelledBy(bool hasLabel)
    {
        if (hasLabel) return _LabelId;

        return InputHtmlAttributes is not null && InputHtmlAttributes.TryGetValue("aria-labelledby", out var value)
            ? value?.ToString()
            : null;
    }

    /// <summary>
    /// The aria-label of the input, which a label of the component's own leaves out - a visible label the
    /// field is tied to already names it, and a second name would be the one a voice user cannot read off
    /// the screen (WCAG 2.2, SC 2.5.3). Where there is none, the consumer's own is kept.
    /// </summary>
    private string? GetAriaLabel(bool hasLabel)
    {
        if (hasLabel) return null;

        if (AriaLabel.HasValue()) return AriaLabel;

        return InputHtmlAttributes is not null && InputHtmlAttributes.TryGetValue("aria-label", out var value)
            ? value?.ToString()
            : null;
    }

    /// <summary>
    /// The aria-describedby of the input: the id of the <see cref="Description"/> added to whatever the
    /// consumer wrote on the component through <see cref="BitInputBase{T}.InputHtmlAttributes"/>, rather than
    /// written over it. The attribute is a list of ids, so a field that points at a validation message of its
    /// own keeps pointing at it while the helper text is read out as well.
    /// </summary>
    private string? GetDescribedBy(bool hasDescription, bool hasCount)
    {
        var custom = InputHtmlAttributes is not null && InputHtmlAttributes.TryGetValue("aria-describedby", out var value)
            ? value?.ToString()
            : null;

        // What is wrong with the tags is the first thing to hear about them. What is drawn inside the field comes
        // next - it is what a sighted user reads there, and it is read in the order it is drawn - then the sentence
        // explaining the field, then the count: "To:, three characters at least, 2 of 5 tags" is the order they are
        // useful in.
        return JoinTokenLists(
            custom,
            ErrorDescriptionId,
            HasAffixText(Prefix, PrefixTemplate) ? _PrefixId : null,
            HasAffixText(Suffix, SuffixTemplate) ? _SuffixId : null,
            hasDescription ? _DescriptionId : null,
            hasCount ? _CountId : null);
    }

    /// <summary>
    /// The aria-invalid of the input: the attribute the base class writes for a failed validation, plus the
    /// refusal of a tag the field is currently wearing - what is sitting in the input was turned down, which
    /// is exactly what the attribute says. Merged rather than written over, since an attribute rendered after
    /// the splatted ones replaces them whatever it holds.
    /// </summary>
    private string? GetAriaInvalid()
    {
        if (IsInvalid) return "true";

        if (_invalidReason != BitTagsInputInvalidReason.None) return "true";

        return GetSplattedInputAttribute("aria-invalid");
    }

    /// <summary>
    /// The width, in characters, of the little input an inline edit opens. A field-sizing sizes it to its
    /// text where it is supported and ignores this; everywhere else it is what keeps a long tag from being
    /// corrected through a box a few characters wide. The floor leaves room for the caret of an empty
    /// edit, and the ceiling keeps one very long tag from pushing every chip beside it onto another line -
    /// the box scrolls from there, as a single line input does.
    /// </summary>
    private int GetEditSize() => Math.Clamp(_editText.Length + 1, 4, 32);

    /// <summary>
    /// Whether an affix is the plain text the field announces with itself rather than markup of the
    /// consumer, which is as likely to be a glyph as a word and so is left out of the description.
    /// </summary>
    private static bool HasAffixText(string? text, RenderFragment? template) => template is null && text.HasValue();

    /// <summary>
    /// How a tag is called wherever the component names it, which is the tag itself unless
    /// <see cref="GetTagName"/> says otherwise - the one place the chip a template draws gets a name.
    /// </summary>
    private string TagName(string tag)
    {
        if (GetTagName is null) return tag;

        try
        {
            return GetTagName(tag) ?? tag;
        }
        catch
        {
            // A function of the consumer must not be able to leave a chip nameless.
            return tag;
        }
    }

    private string GetDismissAriaLabel(string tag)
    {
        return Format(DismissAriaLabelFormat ?? BitStrings.Current.RemoveFormat, TagName(tag));
    }

    /// <summary>
    /// The pressed state of a reorder handle. While nothing is carried every handle is a toggle that is
    /// off, and the one belonging to the tag that has been picked up is the same toggle turned on. The
    /// handles of the other tags while one is carried are not toggles at all - pressing one puts the
    /// carried tag down in its place - so they carry no pressed state to be misread as one.
    /// </summary>
    private string? GetReorderPressed(int index)
    {
        if (_pickedUpTagIndex < 0) return "false";

        return _pickedUpTagIndex == index ? "true" : null;
    }

    private string GetReorderAriaLabel(string tag, int index, string? carried)
    {
        if (carried is not null && _pickedUpTagIndex != index)
        {
            return Format(ReorderDropAriaLabelFormat ?? BitStrings.Current.MoveHereFormat, TagName(carried));
        }

        return Format(ReorderAriaLabelFormat ?? BitStrings.Current.MoveFormat, TagName(tag));
    }

    private string GetEditAriaLabel(string tag)
    {
        return Format(EditAriaLabelFormat ?? BitStrings.Current.EditFormat, TagName(tag));
    }

    /// <summary>
    /// Formats a label of the component, falling back to the tag alone when a format string of the
    /// consumer holds a placeholder that is not filled, so that a mistake in it cannot break the input.
    /// </summary>
    private static string Format(string format, string tag)
    {
        try
        {
            return string.Format(System.Globalization.CultureInfo.CurrentCulture, format, tag);
        }
        catch (FormatException)
        {
            return tag;
        }
    }

    /// <summary>
    /// Calls one of the per-tag functions of the consumer, an exception thrown out of it leaving the chip
    /// with the styling of every other rather than breaking the render of the whole field.
    /// </summary>
    private static string? InvokeTagStyling(Func<string, string?>? selector, string tag)
    {
        if (selector is null) return null;

        try
        {
            return selector(tag);
        }
        catch
        {
            return null;
        }
    }

    private string? BuildTagStyle(string tag, int index, bool focused, bool removable)
    {
        // The declarations are joined with a semicolon rather than with a space, since one that omits its
        // trailing semicolon would otherwise swallow whatever is appended after it.
        string? style = null;

        var duplicate = index == _duplicateTagIndex;

        Append(Styles?.Tag);

        if (removable is false)
        {
            Append(Styles?.FixedTag);
        }

        if (focused)
        {
            Append(Styles?.FocusedTag);
        }

        if (index == _editingTagIndex)
        {
            Append(Styles?.EditingTag);
        }

        if (index == _pickedUpTagIndex)
        {
            Append(Styles?.PickedUpTag);
        }

        if (duplicate)
        {
            Append(Styles?.DuplicateTag);
        }

        // Last, so that a style belonging to this one tag wins over the ones every tag carries.
        Append(InvokeTagStyling(GetTagStyle, tag));

        return style;

        void Append(string? part)
        {
            if (part.HasNoValue()) return;

            style = style is null ? part : $"{style.TrimEnd().TrimEnd(';')};{part}";
        }
    }

    private string BuildTagClass(string tag, int index, bool focused, bool removable)
    {
        // The chip that is being corrected in place: the caret inside it is otherwise the only thing that
        // says which of the tags is the one being edited.
        var editingClass = index == _editingTagIndex ? $"bit-tgi-tag-edt {Classes?.EditingTag}".TrimEnd() : null;

        var custom = Classes?.Tag;
        var focusedClass = focused ? Classes?.FocusedTag : null;

        // A tag the field holds in place looks the same as any other apart from the button it does not
        // carry, so it is marked for the stylesheet that wants to say more about it than that.
        var fixedClass = removable ? null : $"bit-tgi-tag-fix {Classes?.FixedTag}".TrimEnd();

        // The tag being dragged is faded out and the one it hovers over is marked, which is what tells
        // the pointer where the chip would land before it is let go of.
        var dragClass = _draggingTagIndex < 0
            ? null
            : index == _draggingTagIndex
                ? "bit-tgi-tag-drg"
                : index == _dragOverTagIndex ? "bit-tgi-tag-dro" : null;

        // The tag picked up with its handle and waiting to be put down: lifted rather than faded, since
        // unlike the dragged chip it is not also being drawn under the pointer.
        var pickedClass = index == _pickedUpTagIndex ? $"bit-tgi-tag-lft {Classes?.PickedUpTag}".TrimEnd() : null;

        // The tag a refused duplicate collided with, marked until the user types again: "already in the
        // list" is only an answer if it says which one of them it is.
        var duplicateClass = index == _duplicateTagIndex ? $"bit-tgi-tag-dup {Classes?.DuplicateTag}".TrimEnd() : null;

        // A chip a click opens is a chip the pointer has to be told about: without it the caret the field
        // around it shows is the only cursor a clickable value ever wears.
        var clickableClass = OnTagClick.HasDelegate && Disabled is false && _pickedUpTagIndex < 0 ? "bit-tgi-tag-clk" : null;

        var tagClass = InvokeTagStyling(GetTagClass, tag);

        return BitStringJoin.Join(' ', "bit-tgi-tag", custom, focusedClass, fixedClass, dragClass, pickedClass, duplicateClass, editingClass, clickableClass, tagClass)!;
    }

    private string GetTagTabIndex(int index, int count)
    {
        if (Disabled) return "-1";

        // Roving tabindex: the list of tags is a single stop of the tab order, and the arrow keys move
        // between them from there. Without it every dismiss button would be a stop of its own, which
        // puts as many Tab presses between the user and the input as there are tags.
        var active = _focusedTagIndex >= 0 && _focusedTagIndex < count ? _focusedTagIndex : 0;

        return index == active ? "0" : "-1";
    }

    /// <summary>
    /// Says a sentence that is already written, for the one announcement that is drawn as well.
    /// </summary>
    private void Announce(string? message)
    {
        if (message.HasNoValue()) return;

        _announcement = message;
        _announcementId++;
    }

    private void Announce(string? format, params object?[] args)
    {
        if (format.HasNoValue()) return;

        try
        {
            _announcement = string.Format(System.Globalization.CultureInfo.CurrentCulture, format!, args);
            _announcementId++;
        }
        catch (FormatException)
        {
            // A format string of the consumer holding a placeholder the component does not fill must
            // not be able to break the input; the announcement is dropped instead.
        }
    }

    private async Task ReportInvalid(string tag, BitTagsInputInvalidReason reason)
    {
        _invalidMessage = BuildInvalidMessage(tag, reason);

        // The very sentence that is drawn is the one that is said: a message and an announcement that
        // read differently are two accounts of one refusal.
        Announce(_invalidMessage);

        MarkInvalid(tag, reason);

        if (reason == BitTagsInputInvalidReason.Duplicate)
        {
            await OnTagExists.InvokeAsync(tag);
        }

        await OnInvalid.InvokeAsync(new() { Tag = tag, Reason = reason });
    }

    /// <summary>
    /// The sentence a refusal is reported with: the one the consumer writes, or the built-in one, which
    /// names the tag along with the rule that turned it down rather than leaving the user to guess.
    /// </summary>
    private string? BuildInvalidMessage(string tag, BitTagsInputInvalidReason reason)
    {
        if (GetInvalidMessage is not null)
        {
            try
            {
                var message = GetInvalidMessage(new() { Tag = tag, Reason = reason });

                // Only null means "say it the usual way"; an empty string is the consumer asking for
                // silence, exactly as an empty format string is everywhere else on the component.
                if (message is not null) return message.HasValue() ? message : null;
            }
            catch { } // a function of the consumer must not be able to break the input.
        }

        var format = InvalidAnnouncementFormat ?? "{0} was not added. {1}";

        if (format.HasNoValue()) return null;

        try
        {
            return string.Format(System.Globalization.CultureInfo.CurrentCulture, format, TagName(tag), GetInvalidReasonText(reason)).Trim();
        }
        catch (FormatException)
        {
            // A format string of the consumer holding a placeholder the component does not fill must not
            // be able to break the input; the tag alone is still an answer.
            return tag;
        }
    }

    /// <summary>
    /// Why a tag was turned down, in words and with the limit the rule was built on in them: "it is
    /// already in the list" says what "was not added" cannot.
    /// </summary>
    private string GetInvalidReasonText(BitTagsInputInvalidReason reason)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;

        return reason switch
        {
            BitTagsInputInvalidReason.Duplicate => "It is already in the list.",
            BitTagsInputInvalidReason.MaxTags => string.Format(culture, "No more than {0} tags are allowed.", MaxTags),
            BitTagsInputInvalidReason.MinLength => string.Format(culture, "A tag must be at least {0} characters.", MinLength),
            BitTagsInputInvalidReason.Pattern => "It is not in the expected format.",
            BitTagsInputInvalidReason.NotSuggested => "It is not one of the suggestions.",
            BitTagsInputInvalidReason.Validator => "It is not allowed.",
            _ => string.Empty
        };
    }

    /// <summary>
    /// Remembers the rejection so that the field can wear it. A duplicate also names the tag it collided
    /// with - only when that tag is actually drawn, since a chip folded away behind
    /// <see cref="MaxDisplayedTags"/> cannot be pointed at.
    /// </summary>
    private void MarkInvalid(string tag, BitTagsInputInvalidReason reason)
    {
        if (NoInvalidHighlight) return;

        _invalidReason = reason;
        _duplicateTagIndex = -1;

        if (reason == BitTagsInputInvalidReason.Duplicate)
        {
            var index = GetTags().FindIndex(t => string.Equals(t, tag, Comparison));

            if (index >= 0 && index < GetDisplayedTagCount())
            {
                _duplicateTagIndex = index;
            }
        }

        ClassBuilder.Reset();
    }

    /// <summary>
    /// Takes the mark of the last rejection off the field, which every move the user makes does: the
    /// refusal answered a keystroke, and the next one is a new question.
    /// </summary>
    private void ClearInvalid()
    {
        if (_invalidReason == BitTagsInputInvalidReason.None && _duplicateTagIndex < 0 && _invalidMessage is null) return;

        _invalidReason = BitTagsInputInvalidReason.None;
        _duplicateTagIndex = -1;
        _invalidMessage = null;

        ClassBuilder.Reset();
    }

    /// <summary>
    /// Applies the trimming, the <see cref="Transformer"/> and the <see cref="MaxLength"/> to the raw
    /// text, producing the tag that the validation rules and the list itself will see.
    /// </summary>
    private string NormalizeTag(string? raw)
    {
        // A null reaches this from the public API and from a collection holding one; it is the same
        // thing as an empty entry, which the callers drop rather than add.
        var text = raw is null ? string.Empty : NoTrim ? raw : raw.Trim();

        if (Transformer is not null)
        {
            try
            {
                text = Transformer(text) ?? string.Empty;
            }
            catch { } // a transformer of the consumer must not be able to break the input.

            if (NoTrim is false)
            {
                text = text.Trim();
            }
        }

        if (MaxLength > 0 && text.Length > MaxLength)
        {
            text = text[..MaxLength];
        }

        // A field whose only accepted values are the suggestions stores the suggestion rather than the
        // spelling it happened to be typed with: with a case insensitive Comparison, "BLAZOR" is the
        // very same value as "blazor", and a list holding both spellings of one value is a list nothing
        // downstream can group by.
        if (RestrictToSuggestions && text.Length > 0 && Suggestions is not null)
        {
            foreach (var suggestion in Suggestions)
            {
                if (suggestion is null) continue;

                if (string.Equals(suggestion, text, Comparison) is false) continue;

                text = suggestion;
                break;
            }
        }

        return text;
    }

    /// <summary>
    /// Runs every rule a tag has to satisfy. <paramref name="editingIndex"/> is the position of the tag
    /// being edited in place, which changes two of them: the number of tags does not grow, so the
    /// ceiling cannot be reached, and the tag being replaced is not a duplicate of itself.
    /// </summary>
    private bool IsValidTag(string text, List<string> current, out BitTagsInputInvalidReason reason, int editingIndex = -1)
    {
        reason = default;

        if (editingIndex < 0 && MaxTags > 0 && current.Count >= MaxTags)
        {
            reason = BitTagsInputInvalidReason.MaxTags;
            return false;
        }

        if (MinLength > 0 && text.Length < MinLength)
        {
            reason = BitTagsInputInvalidReason.MinLength;
            return false;
        }

        if (_patternRegex is not null)
        {
            var matched = false;
            try
            {
                matched = _patternRegex.IsMatch(text);
            }
            catch (RegexMatchTimeoutException)
            {
                _patternTimedOut = true;
            }

            if (matched is false)
            {
                reason = BitTagsInputInvalidReason.Pattern;
                return false;
            }
        }

        if (RestrictToSuggestions)
        {
            var suggested = Suggestions is not null && Suggestions.Any(s => string.Equals(s, text, Comparison));

            if (suggested is false)
            {
                reason = BitTagsInputInvalidReason.NotSuggested;
                return false;
            }
        }

        if (Validator is not null)
        {
            var valid = false;
            try
            {
                valid = Validator(text);
            }
            catch { } // a validator of the consumer must not be able to break the input.

            if (valid is false)
            {
                reason = BitTagsInputInvalidReason.Validator;
                return false;
            }
        }

        if (Duplicates is false)
        {
            for (var i = 0; i < current.Count; i++)
            {
                if (i == editingIndex) continue;

                if (string.Equals(current[i], text, Comparison) is false) continue;

                reason = BitTagsInputInvalidReason.Duplicate;
                return false;
            }
        }

        return true;
    }



    /// <summary>
    /// The clear button empties the field, and emptying the field takes the button itself away with it, so
    /// the focus would otherwise be dropped on the document body and the user would lose their place
    /// entirely - the very thing the dismiss button of a tag guards against. The caret goes back into the
    /// input, which is where a field that now holds nothing is carried on from.
    /// </summary>
    private async Task HandleClearClick()
    {
        await Clear();

        // A clear that OnBeforeClear called off leaves the button, and the focus that is on it, exactly
        // where they were; only a field that did empty has taken its own clear button away - which a field
        // left holding nothing but the tags CanRemoveTag pins in place has too.
        if (HasRemovableTag() || _inputText.Length > 0) return;

        FocusInput();
    }

    private async Task HandleContainerClick()
    {
        // A read-only field is still focused, exactly as a read-only input is: the caret is what the
        // tags are read and copied out of, and refusing it would only make the field unreachable.
        if (Disabled) return;

        // A tap that lands on the field rather than on a tag is a tap that chose no place to put the
        // carried tag down, so it is put back rather than left hanging over a field the caret has
        // meanwhile returned to.
        PutTagBack();

        await InputElement.FocusAsync();
    }

    private async Task HandleOnFocusIn(FocusEventArgs e)
    {
        if (Disabled) return;

        _hasFocus = true;
        _focusedTagIndex = -1;
        ClassBuilder.Reset();
        StyleBuilder.Reset();
        await OnFocusIn.InvokeAsync(e);
    }

    private async Task HandleOnFocusOut(FocusEventArgs e)
    {
        if (Disabled) return;

        _hasFocus = false;
        ClassBuilder.Reset();
        StyleBuilder.Reset();

        if (ReadOnly is false)
        {
            if (NoAddOnBlur is false)
            {
                await TryAddTag();
            }

            // Whatever is left after that is what could not become a tag (or what was never meant to), and
            // the field was asked not to keep it.
            if (ClearOnBlur)
            {
                await ClearInputText();
            }
        }

        await OnFocusOut.InvokeAsync(e);
    }

    private async Task HandleOnInput(string? value)
    {
        if (Disabled || ReadOnly) return;

        var text = value ?? string.Empty;

        // Typing is the answer to whatever was refused a moment ago, so the mark of that refusal goes
        // with the first keystroke rather than waiting for the next Enter - except for the text of a refusal
        // the script hands back into the input, which is the refusal being shown rather than answered.
        var handedBack = _handedBackText is not null && string.Equals(_handedBackText, text, StringComparison.Ordinal);
        _handedBackText = null;

        if (handedBack is false)
        {
            ClearInvalid();
        }

        if (_separators.Length > 0 && _separators.Any(s => text.Contains(s, StringComparison.Ordinal)))
        {
            // Text arriving with a separator inside it is a finished list rather than something still
            // being typed: while typing, a single character separator never reaches the input at all
            // (the script side holds the keystroke back and the key handler commits the tag instead),
            // so what lands here is a paste, an autofill or a multi character separator. Every piece of
            // it becomes a tag and the input is emptied, which is what turns a comma separated list
            // copied out of a spreadsheet into a row of tags in one go.
            var splitOptions = NoTrim
                ? StringSplitOptions.RemoveEmptyEntries
                : StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;

            var pieces = text.Split(_separators, splitOptions);

            _inputText = string.Empty;

            var added = await TryAddTags(pieces);

            // Nothing of the batch made it in (a single rejected entry typed with its separator, most
            // of the time), so the text is handed back to the user to correct rather than being lost -
            // stripped of the separators, which is what stopped it from being a single tag.
            if (added == 0 && pieces.Length == 1)
            {
                _inputText = pieces[0];
            }
        }
        else
        {
            _inputText = text;
        }

        if (MaxLength > 0 && _inputText.Length > MaxLength)
        {
            _inputText = _inputText[..MaxLength];
        }

        await RaiseOnInput();
    }

    /// <summary>
    /// Raises <see cref="OnInput"/> with the text the field now holds. The typing goes through the rate
    /// limiter, which is what <see cref="DebounceTime"/> and <see cref="ThrottleTime"/> act on; everything
    /// else - a tag committed, the field cleared, the text set from code - is reported at once and takes
    /// a pending callback down with it, since that one would report text the field no longer holds.
    /// </summary>
    private async Task RaiseOnInput(bool immediate = false)
    {
        if (OnInput.HasDelegate is false) return;

        if (immediate || (DebounceTime <= 0 && ThrottleTime <= 0))
        {
            _rateLimiter?.Reset();

            await OnInput.InvokeAsync(_inputText);

            return;
        }

        await (_rateLimiter ??= new()).Run(_inputText, DebounceTime, ThrottleTime,
                               text => InvokeAsync(() => OnInput.InvokeAsync(text)));
    }

    private async Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        if (Disabled) return;

        await OnKeyDown.InvokeAsync(e);

        if (ReadOnly) return;

        if (e.Key == "Enter")
        {
            // JS capture-phase listener already called preventDefault() as needed;
            // just process the tag addition here.
            await TryAddTag();
        }
        else if (e.Key == "Backspace" && _inputText.Length == 0)
        {
            if (NoBackspaceRemove) return;

            await RemoveLastTag();
        }
        else if (e.Key == "Tab" && e.ShiftKey is false && NoAddOnTab is false && _inputText.Length > 0)
        {
            // JS already prevented focus move in capture phase; add the tag.
            await TryAddTag();
        }
        else if (e.IsPlainEscape() && HandlesEscape && _inputText.Length > 0)
        {
            // Escape takes back what is being typed before it takes anything else: throwing a whole
            // list of tags away over a half typed word is not an undo but a loss. Only a plain one: an Escape
            // with a modifier is never claimed from the surface around the field (see EscapeClaim).
            _inputText = string.Empty;

            ClearInvalid();

            await RaiseOnInput(immediate: true);
        }
        else if (e.IsPlainEscape() && ClearsOnEscape(HasRemovableTag()))
        {
            // The clear button is deliberately kept out of the tab order, so Escape is its keyboard
            // equivalent, exactly as it is in BitSearchBox and BitNumberField - once there is nothing
            // left in the input for it to take back, and only where the button itself would be drawn:
            // a field holding nothing but the tags CanRemoveTag pins in place has nothing to clear.
            await Clear();
        }
        else if (e.Key is "ArrowLeft" or "ArrowRight" && _inputText.Length == 0 && CurrentValue?.Count > 0 &&
                 e.Key == (await IsRtlArrowAsync(_js, e.Key) ? "ArrowRight" : "ArrowLeft"))
        {
            // Walking backwards out of an empty input lands on the last tag that is drawn, from where
            // the arrow keys keep moving between the tags.
            FocusTag(GetDisplayedTagCount() - 1);
        }
        else if (_separators.Length > 0 && e.Key.Length == 1 && _separators.Any(s => s == e.Key))
        {
            // JS already prevented the separator char from being typed in capture phase;
            // add the current input text as a tag.
            await TryAddTag();
        }
    }

    /// <summary>
    /// The chip standing for the tags folded away unfolds the list and folds it back, which is what
    /// keeps a tag that is not drawn from being a tag that cannot be reached.
    /// </summary>
    private void HandleOnToggleTags()
    {
        _tagsExpanded = _tagsExpanded is false;

        // Folding the list back would otherwise leave the roving tab stop on a tag that is no longer
        // drawn, which is a list nothing in it can be tabbed to.
        if (_tagsExpanded is false && _focusedTagIndex >= GetDisplayedTagCount())
        {
            _focusedTagIndex = -1;
        }

        PutDownStalePickUp();
    }

    private void HandleOnTagFocusIn(int index)
    {
        if (Disabled) return;

        _focusedTagIndex = index;
    }

    /// <summary>
    /// A click on a tag gives it the focus, so that the arrow keys carry on from the tag the user
    /// pointed at. Not every engine focuses an element that is only focusable through its tabindex on
    /// its own, so it is asked for explicitly rather than being left to the browser.
    /// </summary>
    private async Task HandleOnTagClick(MouseEventArgs e, int index)
    {
        if (Disabled) return;

        // A click landing on another tag while one is being edited is ignored here: the edit input is
        // losing its focus at the very same moment, and HandleOnEditFocusOut is what commits it.
        if (_editingTagIndex >= 0 && _editingTagIndex != index) return;

        // A tag is carried: the whole chip is the place to put it down, not only the handle it was
        // picked up with, a handle being a small target to ask a tap to hit twice.
        if (_pickedUpTagIndex >= 0)
        {
            if (_pickedUpTagIndex == index)
            {
                PutTagBack();
            }
            else
            {
                await DropPickedTag(index);
            }

            return;
        }

        FocusTag(index);

        if (OnTagClick.HasDelegate is false) return;

        // The second click of a double click is the start of the inline edit the dblclick that follows it
        // opens, not a click on the tag of its own: the chip was already opened by the first one.
        if (e.Detail > 1 && EditableTags && ReadOnly is false) return;

        var tags = GetTags();
        if (index < 0 || index >= tags.Count) return;

        await OnTagClick.InvokeAsync(tags[index]);
    }

    /// <summary>
    /// The double click is the pointer gesture that opens the inline edit, matching what the Enter and
    /// F2 keys do on the focused tag.
    /// </summary>
    private void HandleOnTagDoubleClick(int index)
    {
        StartEdit(index);
    }

    private async Task HandleOnTagKeyDown(KeyboardEventArgs e, int index)
    {
        if (Disabled) return;

        var snapshot = GetTags();
        var count = snapshot.Count;
        if (count == 0) return;

        var isRtl = await IsRtlArrowAsync(_js, e.Key);

        // The index names a tag of the list as it was when the key was pressed. A list that changed while the
        // direction was being read (a tag removed or moved by a press handled in the meantime) puts another tag
        // at that index, which this press was never meant for.
        if (GetTags().SequenceEqual(snapshot) is false) return;

        // The navigation walks the tags that are drawn, while a move addresses the list as it really is:
        // sending a tag past the fold is a change to the value, not to where the focus may travel.
        var displayed = GetDisplayedTagCount();
        var previousKey = isRtl ? "ArrowRight" : "ArrowLeft";
        var nextKey = isRtl ? "ArrowLeft" : "ArrowRight";

        // Alt turns the navigation keys into the move commands of the reordering, which is the pointer
        // free equivalent of dragging a chip into place, so it is checked before them.
        if (e.AltKey)
        {
            if (AllowReorder is false || ReadOnly) return;

            if (e.Key == previousKey)
            {
                await MoveTag(index, index - 1);
            }
            else if (e.Key == nextKey)
            {
                await MoveTag(index, index + 1);
            }
            else if (e.Key == "Home")
            {
                await MoveTag(index, 0);
            }
            else if (e.Key == "End")
            {
                await MoveTag(index, count - 1);
            }

            return;
        }

        if (e.Key is "Enter" or "F2")
        {
            if (EditableTags && ReadOnly is false)
            {
                StartEdit(index);
                return;
            }

            // A chip a click opens has to open from the keyboard too, or the way in it stands for is one
            // only a pointer ever has (WCAG 2.2, SC 2.1.1). F2 is the rename key alone, so it is left out.
            if (e.Key == "Enter" && OnTagClick.HasDelegate)
            {
                var tags = GetTags();
                if (index < tags.Count)
                {
                    await OnTagClick.InvokeAsync(tags[index]);
                }
            }

            return;
        }

        if (e.Key == previousKey)
        {
            FocusTag(Math.Max(0, index - 1));
        }
        else if (e.Key == nextKey)
        {
            // Moving past the last tag lands back in the input, which is where the next tag is typed.
            if (index >= displayed - 1)
            {
                FocusInput();
            }
            else
            {
                FocusTag(index + 1);
            }
        }
        else if (e.Key == "Home")
        {
            FocusTag(0);
        }
        else if (e.Key == "End")
        {
            FocusTag(displayed - 1);
        }
        else if (e.Key is "Delete" or "Backspace")
        {
            if (ReadOnly) return;

            var removed = await RemoveTagAt(index);
            if (removed is false) return;

            var remaining = GetDisplayedTagCount();
            if (remaining == 0)
            {
                FocusInput();
            }
            else
            {
                // Delete keeps the focus at the same position (which now holds the next tag), Backspace
                // moves it back to the tag before the removed one, which is what each of them does in a
                // line of text.
                FocusTag(e.Key == "Delete" ? Math.Min(index, remaining - 1) : Math.Max(0, index - 1));
            }
        }
        else if (e.Key == "Escape")
        {
            // A carried tag is put back first: the key takes back the gesture that is still open before
            // it takes the focus out of the list.
            if (_pickedUpTagIndex >= 0)
            {
                // Only the plain key, the one the list claims from the surface around the field: with a modifier
                // the press is that surface's, and the tag stays where it is carried.
                if (e.IsPlainEscape()) PutTagBack();
                return;
            }

            FocusInput();
        }
    }

    private void FocusTag(int index)
    {
        _focusedTagIndex = index;
        _pendingFocusTagIndex = index;
        _pendingFocusInput = false;
        _pendingFocusEdit = false;
    }

    private void FocusInput()
    {
        _focusedTagIndex = -1;
        _pendingFocusTagIndex = -1;
        _pendingFocusInput = true;
        _pendingFocusEdit = false;
    }

    /// <summary>
    /// Moves the tag at <paramref name="from"/> to <paramref name="to"/>, keeping the focus on it so
    /// that several steps can be taken in a row, and doing nothing when the move would leave the list.
    /// </summary>
    private async Task MoveTag(int from, int to)
    {
        ClearInvalid();

        // The positions are about to change under whatever is being carried, so it is put down first:
        // a tag dropped where it was never aimed is worse than one that was never picked up.
        SetPickedUpTag(-1);

        var list = GetTags();

        if (from < 0 || from >= list.Count) return;
        if (to < 0 || to >= list.Count || to == from) return;

        var tag = list[from];

        list.RemoveAt(from);
        list.Insert(to, tag);

        // A tag sent past the fold would otherwise vanish along with the focus that follows it, so the
        // list is unfolded to show where it landed.
        if (to >= GetDisplayedTagCount())
        {
            _tagsExpanded = true;
        }

        // The tag being corrected in place travels with the list, so the edit follows it rather than
        // being left pointing at whatever now stands where it was.
        if (_editingTagIndex == from)
        {
            _editingTagIndex = to;
        }
        else if (_editingTagIndex >= 0)
        {
            if (from < _editingTagIndex && to >= _editingTagIndex) _editingTagIndex--;
            else if (from > _editingTagIndex && to <= _editingTagIndex) _editingTagIndex++;
        }

        FocusTag(to);

        Announce(MovedAnnouncementFormat ?? "{0} moved to position {1} of {2}.", TagName(tag), to + 1, list.Count);

        await SetTagsAsync(list);
        await OnReorder.InvokeAsync(new() { Tag = tag, OldIndex = from, NewIndex = to });
    }

    /// <summary>
    /// Whether the tag at <paramref name="index"/> can be picked up with the pointer, which the tag
    /// being corrected in place is not: its little input needs the drag to select text instead.
    /// </summary>
    private bool CanDragTag(int index)
    {
        return AllowReorder && Disabled is false && ReadOnly is false && _editingTagIndex != index;
    }

    private void HandleOnTagDragStart(int index)
    {
        if (CanDragTag(index) is false) return;

        // The two gestures say the same thing, so the one that was started last is the one that counts.
        SetPickedUpTag(-1);

        _draggingTagIndex = index;
        _dragOverTagIndex = index;
    }

    /// <summary>
    /// The tag the pointer is currently over, which is the position the dragged one would take. It is
    /// only remembered rather than acted upon, so that a drag that is called off leaves the list alone.
    /// </summary>
    private void HandleOnTagDragEnter(int index)
    {
        // Fired for every element of a tag the pointer passes over, not only for the tag.
        if (_draggingTagIndex < 0 || _dragOverTagIndex == index)
        {
            SkipEventRender();
            return;
        }

        _dragOverTagIndex = index;
    }

    private void HandleOnTagDragEnd()
    {
        _draggingTagIndex = -1;
        _dragOverTagIndex = -1;
    }

    /// <summary>
    /// The reorder handle of a tag: it picks the tag up when nothing is carried, puts it back down when it
    /// is the one being carried, and puts the carried one down in this tag's place otherwise. Two taps for
    /// what a drag does in one gesture - which is what makes the reordering reachable from a pointer that
    /// cannot drag at all (WCAG 2.2, SC 2.5.7).
    /// </summary>
    private async Task HandleOnReorderClick(int index)
    {
        if (AllowReorder is false || Disabled || ReadOnly) return;

        var tags = GetTags();
        if (index < 0 || index >= tags.Count) return;

        if (_pickedUpTagIndex == index)
        {
            PutTagBack();
            return;
        }

        if (_pickedUpTagIndex >= 0)
        {
            await DropPickedTag(index);
            return;
        }

        SetPickedUpTag(index);

        Announce(PickedUpAnnouncementFormat ?? "{0} picked up. Select the tag whose place it should take, or press the handle again to put it back.", TagName(tags[index]));
    }

    /// <summary>
    /// Picks a tag up, puts one down, or drops what is carried, resetting the class builder along with it:
    /// the field itself says that something is being carried, so the assignment and the class it decides
    /// are one thing rather than two that can fall out of step.
    /// </summary>
    internal void SetPickedUpTag(int index)
    {
        if (_pickedUpTagIndex == index) return;

        _pickedUpTagIndex = index;

        ClassBuilder.Reset();
    }

    /// <summary>
    /// Puts the carried tag down at <paramref name="index"/>, which is the very same move the drag makes.
    /// </summary>
    private async Task DropPickedTag(int index)
    {
        var from = _pickedUpTagIndex;

        SetPickedUpTag(-1);

        if (from < 0 || from == index) return;

        await MoveTag(from, index);
    }

    /// <summary>
    /// Puts a carried tag back where it was picked up from, which is what a second press of its handle, a
    /// press on the tag itself, the Escape key and a click on the field around it all mean.
    /// </summary>
    private void PutTagBack()
    {
        if (_pickedUpTagIndex < 0) return;

        var tags = GetTags();

        if (_pickedUpTagIndex < tags.Count)
        {
            Announce(PutBackAnnouncementFormat ?? "{0} put back.", TagName(tags[_pickedUpTagIndex]));
        }

        SetPickedUpTag(-1);
    }

    private async Task HandleOnTagDrop(int index)
    {
        var from = _draggingTagIndex;

        HandleOnTagDragEnd();

        if (from < 0 || from == index) return;
        if (AllowReorder is false || Disabled || ReadOnly) return;

        await MoveTag(from, index);
    }



    /// <summary>
    /// Turns the tag at <paramref name="index"/> into the little input that replaces it while it is
    /// being corrected in place.
    /// </summary>
    private void StartEdit(int index)
    {
        if (EditableTags is false || Disabled || ReadOnly) return;

        var list = GetTags();
        if (index < 0 || index >= list.Count) return;

        _editingTagIndex = index;
        _editText = list[index];
        _pendingFocusEdit = true;
        _selectsEditOnFocus = true;
        _focusedTagIndex = index;
        _pendingFocusTagIndex = -1;
        _pendingFocusInput = false;
    }

    private void HandleOnEditInput(string? text)
    {
        // Typing is the answer to whatever the edit was refused for, exactly as it is in the main input.
        ClearInvalid();

        _editText = text ?? string.Empty;
    }

    private async Task HandleOnEditKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            await CommitEdit();
        }
        else if (e.IsPlainEscape())
        {
            // The plain key is the one the edit input claims from the surface around the field: with a modifier
            // the press is that surface's, so it does not cancel the edit as well.
            CancelEdit();
        }
    }

    /// <summary>
    /// Leaving the little input commits what it holds, exactly as leaving the main input commits the
    /// text typed into it. The focus is left wherever it went: the commit is a consequence of the user
    /// having gone somewhere else, and pulling them back into the field would undo the very move that
    /// caused it.
    /// </summary>
    private Task HandleOnEditFocusOut() => CommitEdit(restoreFocus: false);

    private void CancelEdit()
    {
        if (_editingTagIndex < 0) return;

        var index = _editingTagIndex;

        _editingTagIndex = -1;
        _editText = string.Empty;

        FocusTag(index);
    }

    /// <summary>
    /// Commits the inline edit. <paramref name="restoreFocus"/> tells whether the focus belongs back on
    /// the tag: it does when the edit was confirmed from the keyboard, and it does not when the commit
    /// only happened because the focus went somewhere else of its own accord.
    /// </summary>
    private async Task CommitEdit(bool restoreFocus = true)
    {
        if (_editingTagIndex < 0) return;

        ClearInvalid();

        var index = _editingTagIndex;
        var list = GetTags();

        _editingTagIndex = -1;

        // A field that was disabled, made read-only or told to stop offering the inline edit while one was
        // open accepts no change from it: the edit is dropped rather than committed through the back door.
        if (Disabled || ReadOnly || EditableTags is false)
        {
            _editText = string.Empty;
            return;
        }

        if (index >= list.Count) return;

        var original = list[index];
        var typed = _editText;
        var text = NormalizeTag(typed);

        _editText = string.Empty;

        // An edit that empties the tag is how a tag is thrown away from the keyboard without reaching
        // for its dismiss button.
        if (text.Length == 0)
        {
            var removed = await RemoveTagAt(index);

            if (restoreFocus is false) return;

            if (removed is false)
            {
                // The tag is still there - OnBeforeRemove called the removal off, or CanRemoveTag holds
                // this one in place - so the focus belongs back on it rather than in the input.
                FocusTag(index);
            }
            else if (CurrentValue?.Count > 0)
            {
                FocusTag(Math.Min(index, CurrentValue.Count - 1));
            }
            else
            {
                FocusInput();
            }

            return;
        }

        if (string.Equals(text, original, StringComparison.Ordinal))
        {
            if (restoreFocus)
            {
                FocusTag(index);
            }
            return;
        }

        if (IsValidTag(text, list, out var reason, editingIndex: index) is false)
        {
            // Handed back before the refusal is reported rather than after it: a handler of OnInvalid
            // that awaits anything lets the field render in the meantime, and a render with the edit
            // closed tears the little input down and drops the focus on the document body.
            HandBackEdit(index, typed, restoreFocus);

            await ReportInvalid(text, reason);

            return;
        }

        if (OnEdit.HasDelegate)
        {
            var args = new BitTagsInputEditArgs { Tag = original, NewTag = text };
            await OnEdit.InvokeAsync(args);
            if (args.Cancel)
            {
                if (restoreFocus)
                {
                    FocusTag(index);
                }
                return;
            }

            // The handler is allowed to correct the text on its way in, so what is stored is what it
            // left in NewTag rather than what was handed to it - once it has passed the very rules the
            // typed text had to, a rewrite being no way around them.
            var rewritten = NormalizeTag(args.NewTag);

            if (rewritten.Length > 0 && string.Equals(rewritten, text, StringComparison.Ordinal) is false)
            {
                if (IsValidTag(rewritten, list, out var rewriteReason, editingIndex: index) is false)
                {
                    HandBackEdit(index, typed, restoreFocus);

                    await ReportInvalid(rewritten, rewriteReason);

                    return;
                }

                text = rewritten;
            }
        }

        list[index] = text;

        if (restoreFocus)
        {
            FocusTag(index);
        }
        else
        {
            // The tab stop of the list still belongs on the tag that was corrected, even though the
            // focus itself has gone elsewhere.
            _focusedTagIndex = index;
        }

        Announce(EditedAnnouncementFormat ?? "{0} updated.", TagName(text));

        await SetTagsAsync(list);
    }

    /// <summary>
    /// Reopens a refused correction holding the text exactly as it was typed - not as it was normalized,
    /// a trimmed or transformed spelling being one the user never wrote - with the caret at the end of it.
    /// The correction is handed back rather than thrown away: a chip that snaps back to what it said
    /// before takes the typing with it, and an error is the one moment a field must not lose what the
    /// user has just entered. A commit that only happened because the focus went somewhere else is left
    /// alone - leaving the field is abandoning the correction, and pulling the focus back would undo the
    /// very move that caused the commit.
    /// </summary>
    private void HandBackEdit(int index, string typed, bool restoreFocus)
    {
        if (restoreFocus is false) return;

        _editingTagIndex = index;
        _editText = typed;
        _pendingFocusEdit = true;
        _selectsEditOnFocus = false;
        _focusedTagIndex = index;
        _pendingFocusTagIndex = -1;
        _pendingFocusInput = false;
    }

    /// <summary>
    /// What an OnBeforeAdd handler left in place of the tag it was handed, normalized and run through the
    /// very rules the typed text had to pass - a rewrite being a correction, not a way around them. An
    /// empty one is a handler that wrote nothing, which leaves the tag as it stood. A rewrite that is
    /// refused is reported and comes back as null.
    /// </summary>
    private async Task<string?> AcceptRewrittenTag(string text, string? rewritten, List<string> list)
    {
        var normalized = NormalizeTag(rewritten);

        if (normalized.Length == 0 || string.Equals(normalized, text, StringComparison.Ordinal)) return text;

        if (IsValidTag(normalized, list, out var reason)) return normalized;

        await ReportInvalid(normalized, reason);

        return null;
    }

    private async Task TryAddTag()
    {
        if (_inputText.Length == 0) return;

        if (await TryAddTypedTag(_inputText) is false) return;

        // Last, so that the list a consumer reads out of OnInput is the one the tag is already in - the
        // very order a pasted batch is reported in.
        await ClearInputText();
    }

    /// <summary>
    /// Commits the text a typed separator closes, which the script hands over in the keystroke of the separator
    /// itself and takes out of the input right then. The round trip that would otherwise empty the input lands after
    /// the keys typed in the meantime, which then joined the text being committed (a quick "ab,cd," gave the tags
    /// "ab" and "abcd"). The input event the script raises along with the emptying has already told the component
    /// what the input holds, so a tag that is added leaves the input alone. One that is not - refused, called off,
    /// or rewritten into one that is refused - is handed back for the script to put into the input again, the way
    /// the text stays in the input when Enter does not add it, unless the next one is already being typed there.
    /// </summary>
    /// <returns>Whether the text was not taken and goes back into the input.</returns>
    [JSInvokable("CommitSeparatedText")]
    public async Task<bool> _CommitSeparatedText(string text)
    {
        if (IsDisposed || Disabled || ReadOnly || string.IsNullOrEmpty(text)) return false;

        if (MaxLength > 0 && text.Length > MaxLength)
        {
            text = text[..MaxLength];
        }

        var taken = await TryAddTypedTag(text);

        StateHasChanged();

        if (taken) return false;

        _handedBackText = text;

        return true;
    }

    /// <summary>
    /// Runs typed text through the rules and the OnBeforeAdd handler into the list, and tells whether the text is
    /// done with - added, or nothing but whitespace - rather than left for the user to correct.
    /// </summary>
    private async Task<bool> TryAddTypedTag(string typed)
    {
        ClearInvalid();

        var text = NormalizeTag(typed);

        if (text.Length == 0) return true;

        var list = GetTags();

        if (IsValidTag(text, list, out var reason) is false)
        {
            await ReportInvalid(text, reason);
            return false;
        }

        if (OnBeforeAdd.HasDelegate)
        {
            var args = new BitTagsInputBeforeArgs { Tag = text };
            await OnBeforeAdd.InvokeAsync(args);
            if (args.Cancel) return false;

            // The handler is allowed to correct the text on its way in, the way an OnEdit handler is; an
            // empty one is a handler that wrote nothing rather than one calling the add off, Cancel being
            // what does that. A rewrite that is refused leaves the typed text in the input to be corrected.
            var accepted = await AcceptRewrittenTag(text, args.Tag, list);
            if (accepted is null) return false;

            text = accepted;
        }

        list.Add(text);

        Announce(AddedAnnouncementFormat ?? "{0} added.", TagName(text));

        await SetTagsAsync(list);
        await OnAdd.InvokeAsync([text]);

        return true;
    }

    private async Task<int> TryAddTags(string[] tags)
    {
        ClearInvalid();

        var list = GetTags();
        var addedTags = new List<string>();

        foreach (var tag in tags)
        {
            var text = NormalizeTag(tag);
            if (text.Length == 0) continue;

            _patternTimedOut = false;
            if (IsValidTag(text, list, out var reason) is false)
            {
                await ReportInvalid(text, reason);

                // Once the ceiling is reached nothing else of the batch can be added either, so the
                // rest of it is not walked (and not reported) one rejection at a time.
                if (reason == BitTagsInputInvalidReason.MaxTags || _patternTimedOut) break;

                continue;
            }

            if (OnBeforeAdd.HasDelegate)
            {
                var args = new BitTagsInputBeforeArgs { Tag = text };
                await OnBeforeAdd.InvokeAsync(args);
                if (args.Cancel) continue;

                // As above: what the handler leaves in the args is what the list is given, once it has
                // passed the rules - against the list as the batch has grown it so far.
                var accepted = await AcceptRewrittenTag(text, args.Tag, list);
                if (accepted is null) continue;

                text = accepted;
            }

            list.Add(text);
            addedTags.Add(text);
        }

        if (addedTags.Count == 0) return 0;

        // One tag is named, a batch of them is counted: a pasted list of fifty read out name by name is
        // not a confirmation but a wall, and the tags themselves are in the list to be walked through.
        if (addedTags.Count == 1)
        {
            Announce(AddedAnnouncementFormat ?? "{0} added.", TagName(addedTags[0]));
        }
        else
        {
            Announce(AddedManyAnnouncementFormat ?? "{0} tags added.", addedTags.Count);
        }

        await SetTagsAsync(list);
        await OnAdd.InvokeAsync(addedTags);

        return addedTags.Count;
    }

    private async Task HandleRemoveTag(int index)
    {
        if (Disabled || ReadOnly) return;

        var removed = await RemoveTagAt(index);

        // The dismiss button of the removed tag is gone along with it, so the focus would otherwise be
        // dropped on the document body and the user would lose their place entirely. A removal that was
        // called off leaves both the button and the focus exactly where they were.
        if (removed)
        {
            FocusInput();
        }
    }

    /// <summary>
    /// Takes the tag at <paramref name="index"/> off the list. <paramref name="force"/> tells whether the
    /// <see cref="CanRemoveTag"/> predicate applies: it does to every gesture the user makes, and it does
    /// not to the consumer naming a tag through the public API.
    /// </summary>
    private async Task<bool> RemoveTagAt(int index, bool force = false)
    {
        ClearInvalid();

        // The positions the carried tag was picked up at are about to shift under it, and a tag put down
        // somewhere other than where it was aimed is worse than one that was never picked up.
        SetPickedUpTag(-1);

        var list = GetTags();

        if (index < 0 || index >= list.Count) return false;

        var tag = list[index];

        if (force is false && CanRemove(tag) is false) return false;

        if (OnBeforeRemove.HasDelegate)
        {
            var args = new BitTagsInputBeforeArgs { Tag = tag };
            await OnBeforeRemove.InvokeAsync(args);
            if (args.Cancel) return false;
        }

        list.RemoveAt(index);

        if (_focusedTagIndex >= list.Count)
        {
            _focusedTagIndex = list.Count - 1;
        }

        // An edit open on the tag that has just been taken away has nothing left to commit, and one
        // open on a tag that has merely shifted has to follow it rather than the position it sat at.
        if (_editingTagIndex == index)
        {
            _editingTagIndex = -1;
            _editText = string.Empty;
        }
        else if (index < _editingTagIndex)
        {
            _editingTagIndex--;
        }

        Announce(RemovedAnnouncementFormat ?? "{0} removed.", TagName(tag));

        await SetTagsAsync(list.Count > 0 ? list : null);
        await OnRemove.InvokeAsync(tag);

        return true;
    }

    private async Task RemoveLastTag()
    {
        var list = GetTags();
        if (list.Count == 0) return;

        var last = list[^1];

        var removed = await RemoveTagAt(list.Count - 1);

        // The tag is put back where it was typed rather than simply going away, which turns the key from a
        // removal into a correction. A removal that OnBeforeRemove called off leaves the input alone too:
        // the tag is still in the list, and its text sitting in the input next to it would only be added
        // back as a duplicate.
        if (removed is false || BackspaceEditsLastTag is false) return;

        _inputText = last;

        await RaiseOnInput(immediate: true);
    }

    /// <summary>
    /// Empties the input, reporting the emptying through <see cref="OnInput"/> exactly as typing it away
    /// would: a suggestion list of the consumer driven by that callback is otherwise left filtering on a
    /// word that has already become a tag, and goes on offering it.
    /// </summary>
    private async Task ClearInputText()
    {
        if (_inputText.Length == 0) return;

        _inputText = string.Empty;

        await RaiseOnInput(immediate: true);
    }
}
