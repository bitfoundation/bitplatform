using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// A Message displays errors, warnings, or important information. For example, if a file failed to upload an error message should appear.
/// </summary>
public partial class BitMessage : BitComponentBase
{
    // The countdown of the auto-dismiss feature is stepped rather than awaited in one go, so that hovering
    // or focusing the message can hold it (WCAG 2.2.1 Timing Adjustable). This is the length of one step.
    private static readonly TimeSpan _AutoDismissTick = TimeSpan.FromMilliseconds(250);

    // The countdown is held by three things at once - the pointer, the focus and a call of its own - and letting
    // go of one of them is not letting go of the others, so each is tracked apart and the flag the countdown task
    // reads is derived from all three. That flag is written from the render loop and read from the task, so the
    // read has to see the write.
    private volatile bool _isAutoDismissPaused;
    private bool _isPointerOver;
    private bool _isFocusInside;
    private bool _isPausedByApi;

    // The two page-level reasons to hold the countdown, reported by the shared page visibility utility. They are
    // facts about the page rather than about this showing of the message, so a dismissal leaves them alone.
    private bool _isPageHidden;
    private bool _isWindowBlurred;
    private BitPageVisibility? _pageVisibility;
    private bool _isPageVisibilityPending;

    // A hold has no length of its own: a pointer can rest on the message, and a PauseAutoDismiss can go unanswered,
    // for as long as the reader likes. So a held countdown waits on the resume rather than waking four times a
    // second to find the hold still on. This is what the resume opens.
    private TaskCompletionSource? _autoDismissResume;

    // A dismissal can be awaited on the way out, which leaves room for a second one to start alongside it.
    private bool _isDismissing;

    // Latched for the length of one showing of the message, and cleared when it is dismissed or brought back.
    private bool _autoFocusDone;
    private bool _isAnnounced;
    private bool _isAnnouncing;
    private int _showing;
    private TimeSpan? _armedAutoDismissTime;
    private CancellationTokenSource? _autoDismissCts;

    // A CSS animation keeps its own place in time, so a bar handed a new duration would carry on from
    // wherever the previous countdown had got to. This counts the countdowns instead, and the bar is
    // keyed on it, so every re-arming hands the renderer an element it has never seen and the drawing
    // starts over with the countdown it draws.
    private int _autoDismissGeneration;

    // Whether the single line is actually clipped, as the browser measured it: null until it has, which keeps the
    // expander where it always was for a message that has not been measured (a prerender, a test renderer). For a
    // message that reflows instead of folding, it stays true for as long as the message is too narrow for its line.
    // The observer is registered under UniqueId rather than the consumer's Id, which two messages may share and
    // which may change under a running observer; what it is watching for - a fold or a reflow - is kept beside it,
    // null while nothing is watched.
    private bool? _isClipped;
    private bool? _observedReflow;
    private string? _observedElementId;
    private DotNetObjectReference<BitMessage>? _dotnetObj;

    // Whether the browser is telling the message which Escapes are its own (see SyncEscapeWatch), and what it answered
    // for the Escape Blazor is about to hand the key handler (see _OnEscapeVerdict).
    private bool _escapeWatched;
    private string? _escapeWatchedElementId;
    private readonly BitEscapeVerdict _escapeVerdict = new();

    // Held as fields so re-registering them on every parameter set keeps handing the renderer the same
    // delegate instance, which is what lets the diff leave the listener alone.
    private readonly Action<PointerEventArgs> _onPointerEnter;
    private readonly Action<PointerEventArgs> _onPointerLeave;
    private readonly Action _onFocusIn;
    private readonly Action _onFocusOut;
    private readonly Func<KeyboardEventArgs, Task> _onRootKeyDown;
    private readonly RenderFragment _renderTitle;



    [Inject] private IJSRuntime _js { get; set; } = default!;

    // PauseOnPageHidden and PauseOnWindowBlur need the shared BitPageVisibility utility, which only exists where
    // the app registered the bit BlazorUI services. It is resolved through the provider rather than injected, so a
    // message keeps working in an app that never registered them and only those two opt-in features turn off.
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    public BitMessage()
    {
        _onPointerEnter = HandlePointerEnter;
        _onPointerLeave = HandlePointerLeave;
        _onFocusIn = HandleFocusIn;
        _onFocusOut = HandleFocusOut;
        _onRootKeyDown = HandleOnKeyDown;
        _renderTitle = RenderTitle;
    }



    /// <summary>
    /// Gets or sets the cascading parameters for the message component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple message components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitMessageParams.ParamName)]
    public BitMessageParams? CascadingParameters { get; set; }



    /// <summary>
    /// The content of the action to show on the message.
    /// </summary>
    [Parameter] public RenderFragment? Actions { get; set; }

    /// <summary>
    /// Determines the alignment of the content section of the message.
    /// </summary>
    /// <remarks>
    /// The distributions (Start, End, Center and the three Space ones) place the icon and the text along the width of
    /// the message. <see cref="BitAlignment.Baseline"/> and <see cref="BitAlignment.Stretch"/> keep them at the start
    /// and align them across the row instead: Baseline lines the icon up with the first line of the text, Stretch
    /// draws each the full height of the row.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public BitAlignment? Alignment { get; set; }

    /// <summary>
    /// Enables the auto-dismiss feature and sets the time to automatically call the OnDismiss callback.
    /// </summary>
    /// <remarks>
    /// The countdown only runs while dismissing the message would do something at all - that is, while
    /// <see cref="OnDismiss"/> has a handler, <see cref="Dismissible"/> is set, or <see cref="Dismissed"/> is bound
    /// - and while the message is enabled. It is held for as long as a pointer that can rest on the message - a
    /// mouse or a pen, never a touch, which is a tap that is over as soon as it began - is over it, or the focus is
    /// inside it, so the message cannot vanish while it is being read or acted upon (WCAG 2.2.1 Timing
    /// Adjustable); <see cref="PauseOnPageHidden"/> and <see cref="PauseOnWindowBlur"/> hold it while the page is
    /// not being looked at too. Assigning a different value re-arms the countdown.
    /// </remarks>
    [Parameter] public TimeSpan? AutoDismissTime { get; set; }

    /// <summary>
    /// Moves the focus to the message as soon as it is rendered.
    /// </summary>
    /// <remarks>
    /// A message that reports the outcome of something the reader just did is worth being taken to, but moving
    /// the focus is also an interruption: reserve it for the messages that have to be acted upon, and leave the
    /// rest to be announced by the live region. The root is made focusable
    /// (<c>tabindex="-1"</c>) while no explicit <see cref="BitComponentBase.TabIndex"/> is given, so the focus has
    /// somewhere to land.
    /// </remarks>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Switches a single-line message to the <see cref="Multiline"/> layout for as long as its content does not fit
    /// on one line, instead of cutting it off with an ellipsis.
    /// </summary>
    /// <remarks>
    /// A single line that is clipped hides the rest of its text from everyone who reads it with their eyes, which is
    /// what a narrow viewport or a zoomed page does to any message longer than a few words (WCAG 1.4.10 Reflow).
    /// With this set the message keeps its compact single line wherever it fits, and wraps - moving its actions below
    /// the text where they do not fit beside it - wherever it does not, going back to one line once it is given the
    /// room again. The browser measures the fit, so it takes effect once the message is interactive.
    /// <see cref="Truncate"/> is the other answer to the same problem and wins where both are set; a
    /// <see cref="MaxLines"/> cap only holds on a message that is <see cref="Multiline"/> of its own.
    /// </remarks>
    [Parameter] public bool AutoMultiline { get; set; }

    /// <summary>
    /// The content of message.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitMessage.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitMessageClassStyles? Classes { get; set; }

    /// <summary>
    /// The aria-label and the tooltip of the expander button of the message in Truncate mode while it is expanded.
    /// </summary>
    [Parameter] public string CollapseAriaLabel { get; set; } = "Collapse";

    /// <summary>
    /// Gets or sets the icon for the collapse button in Truncate mode using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="CollapseIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="CollapseIconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: <c>CollapseIcon="BitIconInfo.Bi(\"gear-fill\")"</c>
    /// FontAwesome: <c>CollapseIcon="BitIconInfo.Fa(\"solid house\")"</c>
    /// Custom CSS: <c>CollapseIcon="BitIconInfo.Css(\"my-icon-class\")"</c>
    /// </example>
    [Parameter] public BitIconInfo? CollapseIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the collapse icon in Truncate mode from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.ChevronUp</c>).
    /// <br />
    /// Browse available names in <c>BitIconName</c> of the <c>Bit.BlazorUI.Icons</c> nuget package or the gallery:
    /// <see href="https://blazorui.bitplatform.dev/iconography"/>.
    /// <br />
    /// For external icon libraries, use <see cref="CollapseIcon"/> instead.
    /// </remarks>
    [Parameter] public string? CollapseIconName { get; set; }

    /// <summary>
    /// The general color of the message.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Message-*</c> color variables (color, background, border color,
    /// focus color); left unset, the message is Info unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The alias for ChildContent.
    /// </summary>
    [Parameter] public RenderFragment? Content { get; set; }

    /// <summary>
    /// Holds the content of the message back for one render, so its live region is already on the page when the
    /// text lands in it.
    /// </summary>
    /// <remarks>
    /// A live region announces what changes inside it, so a region that arrives with its text already in place is
    /// a change of nothing and several screen readers stay silent. Setting this renders the region empty first and
    /// fills it on the next render, once the page has been painted with the empty region (in every render mode,
    /// WebAssembly included), which is what makes the announcement reliable for a message that appears
    /// in answer to something the reader just did. It costs the message one frame, so leave it off where the
    /// message is part of the page from the start and there is nothing to announce anyway.
    /// <br />
    /// A statically rendered page has no next render to fill the region in, so there the text is rendered right away.
    /// </remarks>
    [Parameter] public bool DelayedAnnouncement { get; set; }

    /// <summary>
    /// The aria-label and the tooltip of the dismiss button of the message.
    /// </summary>
    [Parameter] public string DismissAriaLabel { get; set; } = "Dismiss";

    /// <summary>
    /// Determines whether the message has been dismissed, which is two-way bindable. A dismissed message renders nothing.
    /// </summary>
    /// <remarks>
    /// The message only sets this itself while it owns its dismissal - that is, while <see cref="Dismissible"/> is
    /// set or this parameter is bound - so a message that only reports the dismissal through <see cref="OnDismiss"/>
    /// keeps being rendered until its owner takes it off the page, the way it always has. Setting it back to
    /// <c>false</c> brings the message back and re-arms its <see cref="AutoDismissTime"/> countdown.
    /// </remarks>
    [Parameter, TwoWayBound, CallOnSet(nameof(HandleDismissedChanged))]
    public bool Dismissed { get; set; }

    /// <summary>
    /// Renders the dismiss button and lets the message dismiss itself, without an <see cref="OnDismiss"/> handler
    /// having to take it off the page.
    /// </summary>
    /// <remarks>
    /// Dismissing sets <see cref="Dismissed"/>, so the message stops rendering on its own, and still invokes
    /// <see cref="OnDismiss"/> for whoever needs to know about it.
    /// </remarks>
    [Parameter] public bool Dismissible { get; set; }

    /// <summary>
    /// The icon for the dismiss button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="DismissIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="DismissIconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: <c>DismissIcon="BitIconInfo.Bi(\"x-circle-fill\")"</c>
    /// FontAwesome: <c>DismissIcon="BitIconInfo.Fa(\"solid xmark\")"</c>
    /// Custom CSS: <c>DismissIcon="BitIconInfo.Css(\"my-dismiss-icon\")"</c>
    /// </example>
    [Parameter] public BitIconInfo? DismissIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the dismiss icon from the built-in Fluent UI icons. If unset, default will be the Fluent UI <c>Cancel</c> icon.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.Blocked2Solid</c>).
    /// <br />
    /// Browse available names in <c>BitIconName</c> of the <c>Bit.BlazorUI.Icons</c> nuget package or the gallery:
    /// <see href="https://blazorui.bitplatform.dev/iconography"/>.
    /// <br />
    /// For external icon libraries, use <see cref="DismissIcon"/> instead.
    /// </remarks>
    [Parameter] public string? DismissIconName { get; set; }

    /// <summary>
    /// Invokes the <see cref="OnDismiss"/> callback when the Escape key is pressed while the focus is inside the message.
    /// </summary>
    /// <remarks>
    /// The shortcut is only wired up while dismissing the message would do something at all - that is, while
    /// <see cref="OnDismiss"/> has a handler, <see cref="Dismissible"/> is set, or <see cref="Dismissed"/> is bound.
    /// Since the message itself is not focusable by default, set <see cref="BitComponentBase.TabIndex"/> to
    /// <c>0</c> to let a keyboard user reach it without first landing on the dismiss button or one of the action
    /// buttons.
    /// </remarks>
    [Parameter] public bool DismissOnEscape { get; set; }

    /// <summary>
    /// Determines the elevation of the message, a scale from 1 to 24.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public int? Elevation { get; set; }

    /// <summary>
    /// The aria-label and the tooltip of the expander button of the message in Truncate mode while it is collapsed.
    /// </summary>
    [Parameter] public string ExpandAriaLabel { get; set; } = "Expand";

    /// <summary>
    /// Determines whether the truncated content of the message is expanded, which is two-way bindable.
    /// </summary>
    /// <remarks>
    /// Only meaningful together with <see cref="Truncate"/>. Binding this parameter lets the expanded state be
    /// controlled and observed from outside, for example to expand every message of a list at once.
    /// </remarks>
    [Parameter, TwoWayBound]
    public bool Expanded { get; set; }

    /// <summary>
    /// Gets or sets the icon for the expand button in Truncate mode using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="ExpandIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="ExpandIconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: <c>ExpandIcon="BitIconInfo.Bi(\"chevron-double-down\")"</c>
    /// FontAwesome: <c>ExpandIcon="BitIconInfo.Fa(\"solid chevron-down\")"</c>
    /// Custom CSS: <c>ExpandIcon="BitIconInfo.Css(\"my-expand-icon\")"</c>
    /// </example>
    [Parameter] public BitIconInfo? ExpandIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the expand icon in Truncate mode from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.ChevronDown</c>).
    /// <br />
    /// Browse available names in <c>BitIconName</c> of the <c>Bit.BlazorUI.Icons</c> nuget package or the gallery:
    /// <see href="https://blazorui.bitplatform.dev/iconography"/>.
    /// <br />
    /// For external icon libraries, use <see cref="ExpandIcon"/> instead.
    /// </remarks>
    [Parameter] public string? ExpandIconName { get; set; }

    /// <summary>
    /// Prevents rendering the icon of the message.
    /// </summary>
    [Parameter] public bool HideIcon { get; set; }

    /// <summary>
    /// Gets or sets the icon to display using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="IconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: <c>Icon="BitIconInfo.Bi(\"info-circle-fill\")"</c>
    /// FontAwesome: <c>Icon="BitIconInfo.Fa(\"solid circle-info\")"</c>
    /// Custom CSS: <c>Icon="BitIconInfo.Css(\"my-message-icon\")"</c>
    /// </example>
    [Parameter] public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// The text that says out loud what the icon of the message means, for readers who never see it.
    /// </summary>
    /// <remarks>
    /// The icon itself is decorative markup and is hidden from assistive technology, so the severity it stands for
    /// is lost unless the text of the message says it too. Where it does not - a bare "Your session expires in 5
    /// minutes." on a Warning message - set this to a word like "Warning": it is rendered invisibly at the start of
    /// the announced region, so the announcement leads with it. Leave it unset where the message already reads as
    /// what it is, so the announcement is not padded with a word that adds nothing.
    /// </remarks>
    [Parameter] public string? IconAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.Info</c>).
    /// <br />
    /// Browse available names in <c>BitIconName</c> of the <c>Bit.BlazorUI.Icons</c> nuget package or the gallery:
    /// <see href="https://blazorui.bitplatform.dev/iconography"/>.
    /// <br />
    /// If unset, the icon will be selected automatically based on <see cref="Color"/>.
    /// <br />
    /// For external icon libraries, use <see cref="Icon"/> instead.
    /// </remarks>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// The custom template to render in place of the icon of the message, which takes precedence over
    /// <see cref="Icon"/> and <see cref="IconName"/>.
    /// </summary>
    /// <remarks>
    /// Use it where the leading glyph is more than an icon font can carry - a spinner while something is still
    /// running, an avatar, an inline image. It renders inside the same icon container, so it keeps the spacing and
    /// the alignment of the icon it replaces, and it is hidden from assistive technology just as the icon is.
    /// </remarks>
    [Parameter] public RenderFragment? IconTemplate { get; set; }

    /// <summary>
    /// Caps how many lines the content of the message may wrap over before it is clipped, in
    /// <see cref="Multiline"/> mode.
    /// </summary>
    /// <remarks>
    /// A multiline message grows with whatever is put in it, which is what makes one long message able to push the
    /// page around. This holds it to a fixed number of lines and ends the last one with an ellipsis. Pair it with
    /// <see cref="Truncate"/> to give the reader the expander button that unfolds the rest, the way a truncated
    /// single-line message has one - without it the text past the cap can only be reached by a screen reader.
    /// Values below <c>1</c>, and any value at all on a single-line message, leave the message as it was.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public int? MaxLines { get; set; }

    /// <summary>
    /// Determines if the message is multi-lined. If false, and the text overflows over buttons or to another line, it is clipped.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public bool Multiline { get; set; }

    /// <summary>
    /// Reports that the message was dismissed, and renders the dismiss button that does it. Without a handler and
    /// without <see cref="Dismissible"/>, the message has no dismiss button at all.
    /// </summary>
    /// <remarks>
    /// Taking the message off the page is left to this callback. Use <see cref="Dismissible"/> instead - on its own
    /// or alongside this one - to have the message do that itself. It is invoked whatever the dismissal came from:
    /// the button, the Escape key, the <see cref="AutoDismissTime"/> countdown or a <see cref="DismissAsync()"/>
    /// call; use <see cref="OnDismissing"/> to tell them apart, or to refuse one.
    /// </remarks>
    [Parameter] public EventCallback OnDismiss { get; set; }

    /// <summary>
    /// Callback invoked before the message is dismissed, letting the dismissal be cancelled.
    /// </summary>
    /// <remarks>
    /// Set <c>Cancel</c> on the provided <see cref="BitMessageDismissArgs"/> to keep the message where it is, and
    /// read its <c>Reason</c> to tell the dismiss button, the Escape key, the countdown and a
    /// <see cref="DismissAsync()"/> call apart - refusing to let a countdown take away a message that has not been
    /// read yet is not the same as refusing the button the reader just pressed. Since the callback is awaited, it
    /// can also run asynchronous work like a confirmation prompt.
    /// <br />
    /// Refusing a countdown keeps the countdown too: the message is given its <see cref="AutoDismissTime"/> over
    /// again, so it is not left standing there with an exhausted bar and no timer behind it.
    /// </remarks>
    [Parameter] public EventCallback<BitMessageDismissArgs> OnDismissing { get; set; }

    /// <summary>
    /// Holds the <see cref="AutoDismissTime"/> countdown while the page is hidden - a background tab, a minimized
    /// window - so the message is not gone before anyone has looked at it.
    /// </summary>
    /// <remarks>
    /// It needs the bit BlazorUI services to be registered (<c>AddBitBlazorUIServices</c>); without them the
    /// countdown runs as it otherwise would.
    /// </remarks>
    [Parameter] public bool PauseOnPageHidden { get; set; }

    /// <summary>
    /// Holds the <see cref="AutoDismissTime"/> countdown while the window does not have the focus.
    /// </summary>
    /// <remarks>
    /// A window covered by another one, or whose focus went to the dev tools, is not hidden, so
    /// <see cref="PauseOnPageHidden"/> alone lets the countdown run behind whatever is in front of it. It needs the
    /// bit BlazorUI services to be registered (<c>AddBitBlazorUIServices</c>); without them the countdown runs as it
    /// otherwise would.
    /// </remarks>
    [Parameter] public bool PauseOnWindowBlur { get; set; }

    /// <summary>
    /// How urgently the message interrupts a screen reader, independently of the role it is announced under.
    /// </summary>
    /// <remarks>
    /// The role of the message already carries an urgency of its own - <c>alert</c> interrupts, <c>status</c> waits
    /// its turn - and that is what most messages want, so this is left unset unless the two have to be told apart:
    /// an <c>alert</c> that should not cut in on what the reader is being told, a <c>status</c> that has to be heard
    /// at once, or a <see cref="BitPoliteness.Off"/> that keeps the role but stops the announcement.
    /// </remarks>
    [Parameter] public BitPoliteness? Politeness { get; set; }

    /// <summary>
    /// Custom role to apply to the message text.
    /// </summary>
    /// <remarks>
    /// If unset, the role is derived from <see cref="Color"/>: the colors that carry urgency
    /// (Warning, SevereWarning and Error) announce as <c>alert</c>, every other color as <c>status</c>.
    /// </remarks>
    [Parameter] public string? Role { get; set; }

    /// <summary>
    /// Renders a bar along the bottom edge of the message that runs down as its <see cref="AutoDismissTime"/> does.
    /// </summary>
    /// <remarks>
    /// It turns the countdown into something the reader can see coming instead of having the message vanish out of
    /// nowhere, and it holds exactly where the countdown holds - while the pointer is over the message or the focus
    /// is inside it. It only renders where there is a countdown to show.
    /// </remarks>
    [Parameter] public bool ShowAutoDismissProgress { get; set; }

    /// <summary>
    /// The size of Message, Possible values: Small | Medium | Large
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Message-*</c> size variables (font size, icon size, progress height);
    /// left unset, the message is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Removes the rounded corners of the message so it can sit flush against the edges of its container as a banner.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Square { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitMessage.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitMessageClassStyles? Styles { get; set; }

    /// <summary>
    /// Washes the surface an Outline or a Text message leaves to the page with a faint tint of its color.
    /// </summary>
    /// <remarks>
    /// It is the soft look most alerts take: Outline with a tint keeps the border around the wash, Text with a
    /// tint drops it. The text stays on the role foreground, which keeps its 4.5:1 contrast on the tint. The
    /// tint is the theme's <c>--bit-clr-&lt;role&gt;-tint</c> token, translucent by default so it tints
    /// whatever surface the message sits on. A Fill message is filled already, so it ignores this.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Tinted { get; set; }

    /// <summary>
    /// The title (heading) of the message, rendered above the content in multiline mode and ahead of it otherwise.
    /// </summary>
    /// <remarks>
    /// A short title makes a message scannable, which matters most where several of them stack up.
    /// Use <see cref="TitleTemplate"/> instead to render markup as the title.
    /// </remarks>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// The HTML element the title of the message is rendered as. The default is a <c>div</c>.
    /// </summary>
    /// <remarks>
    /// Set it to a heading (<c>h2</c> ... <c>h6</c>) where the message is a section of the page a reader should be
    /// able to jump to, the way a screen reader's heading list works. Pick the level that fits the outline of the
    /// page around it rather than the look: the title keeps the type of the message whatever element it is
    /// rendered as.
    /// </remarks>
    [Parameter] public string? TitleElement { get; set; }

    /// <summary>
    /// The custom template to render as the title (heading) of the message, which takes precedence over <see cref="Title"/>.
    /// </summary>
    [Parameter] public RenderFragment? TitleTemplate { get; set; }

    /// <summary>
    /// Determines if the message text is truncated.
    /// If true, a button will render to toggle between a single line view and multiline view.
    /// </summary>
    /// <remarks>
    /// It is for the message that has to fit in a tight space: the content is clipped to one line and the button
    /// unfolds it, so the whole of it is still reachable without the message taking the room to show it. The
    /// button is only rendered while something is actually clipped (or unfolded), as the browser measures it, so a
    /// text that fits is not handed a button that unfolds nothing.
    /// <br />
    /// On a <see cref="Multiline"/> message there is nothing folded away to unfold, so this does nothing on its own
    /// there; give that message a <see cref="MaxLines"/> cap and the same button appears, unfolding it past the cap
    /// instead of past the single line.
    /// </remarks>
    [Parameter] public bool Truncate { get; set; }

    /// <summary>
    /// The variant of the message.
    /// </summary>
    /// <remarks>
    /// Fill paints the surface in the role color and the text in its on-color. Outline and Text leave the surface to
    /// the page, so their text takes the role color shaded toward the foreground, which keeps it at a 4.5:1 contrast;
    /// <see cref="Tinted"/> washes that surface with a faint tint of the role.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitVariant? Variant { get; set; }



    /// <summary>
    /// Dismisses the message the same way its dismiss button does: <see cref="OnDismissing"/> gets its say, the
    /// countdown is stopped, the message takes itself off the page while it owns its dismissal, and
    /// <see cref="OnDismiss"/> is invoked.
    /// </summary>
    public Task DismissAsync() => DismissAsync(BitMessageDismissReason.Programmatic);

    /// <summary>
    /// Unfolds the truncated content of the message, the way its expander button does.
    /// </summary>
    /// <remarks>
    /// Only meaningful together with <see cref="Truncate"/>. A binding on <see cref="Expanded"/> follows the call
    /// just as it follows a press of the button.
    /// </remarks>
    public Task ExpandAsync() => SetExpandedAsync(true);

    /// <summary>
    /// Folds the truncated content of the message back into a single line, the way its expander button does.
    /// </summary>
    public Task CollapseAsync() => SetExpandedAsync(false);

    /// <summary>
    /// Turns the truncated content of the message over: unfolds it while it is folded, folds it while it is not.
    /// </summary>
    public Task ToggleExpandAsync() => SetExpandedAsync(Expanded is false);

    /// <summary>
    /// Holds the <see cref="AutoDismissTime"/> countdown where it is, the way hovering the message does.
    /// </summary>
    /// <remarks>
    /// The countdown is already held while the pointer is over the message or the focus is inside it; this is for
    /// holding it over something the message cannot see, such as a menu of its own that opened somewhere else. The
    /// hold lasts as long as any one of the three reasons for it does, and the countdown bar holds with it.
    /// </remarks>
    public void PauseAutoDismiss()
    {
        _isPausedByApi = true;

        RefreshAutoDismissHold();
    }

    /// <summary>
    /// Lets the <see cref="AutoDismissTime"/> countdown spend its time again after a
    /// <see cref="PauseAutoDismiss"/>, from wherever it was held.
    /// </summary>
    public void ResumeAutoDismiss()
    {
        _isPausedByApi = false;

        RefreshAutoDismissHold();
    }

    /// <summary>
    /// Moves the focus to the message.
    /// </summary>
    /// <remarks>
    /// The focus only lands where there is something to land on, so the message has to be focusable: either give it
    /// a <see cref="BitComponentBase.TabIndex"/> or set <see cref="AutoFocus"/>, which makes it focusable on its own.
    /// </remarks>
    public ValueTask FocusAsync() => Dismissed ? ValueTask.CompletedTask : RootElement.FocusAsync();

    /// <summary>
    /// Called by the overflow observer of a truncated or auto-multiline message whenever its text goes from fitting
    /// to being clipped or back, so the expander is only offered where there is something to unfold and the line
    /// only wraps where it would otherwise be cut off.
    /// <br />
    /// <strong>This method is intended for internal use and should not be called directly.</strong>
    /// </summary>
    [JSInvokable("OnOverflowChange")]
    public void _OnOverflowChange(bool isClipped)
    {
        if (IsDisposing || _isClipped == isClipped) return;

        _isClipped = isClipped;

        StateHasChanged();
    }

    /// <summary>
    /// Called by the browser as each Escape goes down inside a message that dismisses on it, ahead of the keydown
    /// Blazor then dispatches, with whether the key belongs to something inside the message instead - a field that
    /// clears on it, a surface rendered inside the message - so the key handler that runs next leaves it alone.
    /// <br />
    /// <strong>This method is intended for internal use and should not be called directly.</strong>
    /// </summary>
    [JSInvokable("OnEscapeVerdict")]
    public void _OnEscapeVerdict(bool foreign)
    {
        _escapeVerdict.Set(foreign);
    }



    protected override string RootElementClass => "bit-msg";

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        // Baseline and Stretch say nothing about where along the width the content goes (justify-content has no
        // baseline, and lays a stretch out as flex-start), so they leave it at the start and line the icon and the
        // text up across the row instead: on the first line of the text, or each the full height of the row.
        parts.Add(Alignment.ForMainAxis() switch
        {
            BitAlignment.Start => "--bit-msg-justifycontent:flex-start",
            BitAlignment.End => "--bit-msg-justifycontent:flex-end",
            BitAlignment.Center => "--bit-msg-justifycontent:center",
            BitAlignment.SpaceBetween => "--bit-msg-justifycontent:space-between",
            BitAlignment.SpaceAround => "--bit-msg-justifycontent:space-around",
            BitAlignment.SpaceEvenly => "--bit-msg-justifycontent:space-evenly",
            _ => "--bit-msg-justifycontent:flex-start"
        });

        parts.Add(Alignment switch
        {
            BitAlignment.Baseline => "--bit-msg-alignitems:baseline",
            BitAlignment.Stretch => "--bit-msg-alignitems:stretch",
            _ => string.Empty
        });

        // The shadow scale only has the 24 steps the theme declares, so anything outside it would resolve
        // to an undefined custom property and drop the whole declaration.
        if (Elevation is >= 1 and <= 24)
        {
            parts.Add($"--bit-msg-boxshadow:var(--bit-shd-{Elevation.Value})");
        }

        // Only handed over where the cap is actually read, so a single-line message is not left carrying a
        // custom property nothing on it looks at.
        if (_HasMaxLines)
        {
            parts.Add($"--bit-msg-maxlines:{MaxLines!.Value.ToString(CultureInfo.InvariantCulture)}");
        }
    }

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Variant switch
        {
            BitVariant.Fill => "bit-msg-fil",
            BitVariant.Outline => "bit-msg-otl",
            BitVariant.Text => "bit-msg-txt",
            _ => "bit-msg-fil"
        });

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default from
        // a choice: the public --bit-Message-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-msg"));

        parts.Add(BitCssClasses.Size(Size, "bit-msg"));

        parts.Add(Square, "bit-msg-sqr");

        parts.Add(Tinted && Variant is BitVariant.Outline or BitVariant.Text, "bit-msg-tnt");
    }

    protected override void OnParametersSet()
    {
        // The cascade fills in what the message left unset before anything below reads it: the countdown is armed,
        // and the listeners are wired up, off the values it hands over.
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();

        RegisterInteractionHandlers();

        // A PauseOnPageHidden or PauseOnWindowBlur turned off while it is holding the countdown has no event of its
        // own coming - the next visibility change might never happen - so the hold is weighed again here.
        RefreshAutoDismissHold();

        // Before the first render the timer is armed by OnAfterRenderAsync instead, so that a message that
        // never makes it to the DOM never starts counting down.
        if (IsRendered) ArmAutoDismiss();

        // A statically rendered page has no render after this one to hand the held-back text over in, so a delayed
        // announcement would leave the message empty for good - and a page that arrives is read rather than
        // announced, so there is nothing to hold the text back for. A prerender is followed by the interactive
        // render that replaces it, so it holds the text back as usual: that render then puts it in once, rather than
        // taking a prerendered text away and putting it back.
        if (DelayedAnnouncement && _isAnnounced is false && IsRenderedStatically())
        {
            _isAnnounced = true;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // A message rendered into a page that is already hidden or blurred starts out held, so what is already known
        // of the page is taken before the first countdown is armed. The browser's own answer is waited for last,
        // so nothing below is held up by the round trip it takes.
        var pageVisibilityInit = SyncPageVisibility();

        if (firstRender && IsDisposed is false)
        {
            ArmAutoDismiss();
        }

        await HandleAutoFocus();

        // Waited for last, like the page's visibility: it waits for a paint, which nothing below has to wait for.
        var announcement = HandleDelayedAnnouncement();

        await SyncOverflowObserver();

        await SyncEscapeWatch();

        await pageVisibilityInit;

        await announcement;
    }



    // The autofocus attribute is only honoured while the element is being inserted, which leaves out the message
    // brought back by a Dismissed binding into markup that is already on the page. The move is made once per
    // showing: the latch is cleared when the message is dismissed, so a re-shown message is taken to again.
    private async Task HandleAutoFocus()
    {
        if (AutoFocus is false || Dismissed || _autoFocusDone) return;

        _autoFocusDone = true;

        await RootElement.FocusSafelyAsync();
    }

    // Whether the single line is clipped is something only the browser can tell, so a message that can fold or
    // reflow asks it to watch, and stops asking once it can do neither or is off the page. A message that comes
    // back is a new element, and one that went from folding to reflowing is watched for something else, so both
    // are watched afresh. The element is compared as well as the mode: over a circuit the message can be dismissed and
    // shown again before the browser has confirmed the first of the two renders, and then it is never seen off the page.
    private async Task SyncOverflowObserver()
    {
        bool? observe = (_CanFold || _CanReflow) && Dismissed is false && IsDisposed is false ? _CanReflow : null;

        var elementId = observe is null ? null : RootElement.Id;

        if (observe == _observedReflow && elementId == _observedElementId) return;

        _observedReflow = observe;
        _observedElementId = elementId;
        _isClipped = null;

        if (observe is null)
        {
            try
            {
                await _js.BitMessageDispose(UniqueId);
            }
            catch (JSDisconnectedException) { } // the circuit is gone, and the observer with it
            catch (JSException) { } // there was no observer to stop

            return;
        }

        _dotnetObj ??= DotNetObjectReference.Create(this);

        try
        {
            await _js.BitMessageObserveOverflow(UniqueId, RootElement, _dotnetObj, observe.Value);
        }
        catch (JSDisconnectedException) { } // the circuit is gone, nothing to observe
        catch (JSException) { } // without the observer the expander is rendered, as it always was
    }

    // The key handler hears every Escape pressed inside the message, the ones a component or a surface inside it took
    // first included, so the browser tells it which are its own (Utils.watchEscapeClaim) for as long as it claims the
    // key at all. A message that comes back is a new element, so it is watched afresh (see SyncOverflowObserver).
    private async Task SyncEscapeWatch()
    {
        var watch = _EscapeClaim is not null && Dismissed is false && IsDisposed is false;

        var elementId = watch ? RootElement.Id : null;

        if (watch == _escapeWatched && elementId == _escapeWatchedElementId) return;

        _escapeWatched = watch;
        _escapeWatchedElementId = elementId;
        _escapeVerdict.Reset();

        try
        {
            if (watch)
            {
                _dotnetObj ??= DotNetObjectReference.Create(this);

                await _js.BitUtilsWatchEscapeClaim(UniqueId, RootElement, _dotnetObj);
            }
            else
            {
                await _js.BitUtilsUnwatchEscapeClaim(UniqueId);
            }
        }
        catch (JSDisconnectedException) { } // the circuit is gone, and the listener with it
        catch (JSException) { } // without the listener every Escape is taken for the message's own, as it always was
    }

    // Subscribed the first time a countdown asks for it, and kept until the message is disposed: the hold is read
    // through the parameters that asked for it (see _IsPageHeld), so a subscription nobody asks for any more holds
    // nothing. The utility is a scoped service of the library, so an app that registered none simply goes without.
    // The subscription and what the utility already knows are taken synchronously; the returned task is the
    // browser's answer, which is applied once it arrives.
    private Task SyncPageVisibility()
    {
        if (_pageVisibility is not null || IsDisposed) return Task.CompletedTask;
        if ((PauseOnPageHidden || PauseOnWindowBlur) is false || _HasAutoDismiss is false) return Task.CompletedTask;

        _pageVisibility = _serviceProvider?.GetService(typeof(BitPageVisibility)) as BitPageVisibility;
        if (_pageVisibility is null) return Task.CompletedTask;

        _pageVisibility.OnChange += HandlePageVisibilityChange;
        _pageVisibility.OnWindowFocusChange += HandleWindowFocusChange;

        // Until the page has answered, the countdown armed right after this could be running down in a tab that is
        // already hidden, so it starts held back, the way a snack bar's does.
        _isPageVisibilityPending = true;

        ApplyPageVisibility();

        return InitPageVisibility(_pageVisibility);
    }

    // Only the first call is waited for, and the utility bounds it with a timeout of its own: one that failed (the
    // script not loaded yet, a round trip that timed out) settles as not held, and is retried by the utility itself,
    // whose answer arrives as a change like any other - the message does not have to render again to get it.
    private async Task InitPageVisibility(BitPageVisibility pageVisibility)
    {
        try
        {
            await pageVisibility.Init();
        }
        finally
        {
            _isPageVisibilityPending = false;
        }

        ApplyPageVisibility();
    }

    private void ApplyPageVisibility()
    {
        if (IsDisposed || _pageVisibility is null) return;

        _isPageHidden = _pageVisibility.IsHidden;
        _isWindowBlurred = _pageVisibility.IsWindowBlurred;

        RefreshAutoDismissHold();
    }

    // A live region announces what changes inside it, so the text is handed to it one render after the region
    // itself reaches the page rather than arriving with it. Like the focus, it is done once per showing.
    // The render that fills it waits for the page to be painted with the empty region first (Message.afterPaint): on
    // WebAssembly a render made right here lands in the same browser task as the one that put the region on the page,
    // so the region would reach the accessibility tree with its text already in it - a change of nothing.
    private async Task HandleDelayedAnnouncement()
    {
        if (DelayedAnnouncement is false || Dismissed || _isAnnounced || _isAnnouncing) return;

        _isAnnouncing = true;

        var showing = _showing;

        try
        {
            await _js.BitMessageAfterPaint();
        }
        catch (JSDisconnectedException) { } // the circuit is gone, and the page with it
        catch (JSException) { } // without the wait the text follows right away, as it always did
        catch (TaskCanceledException) { } // a round trip that timed out has waited long enough
        finally
        {
            _isAnnouncing = false;
        }

        if (IsDisposed || DelayedAnnouncement is false || Dismissed || _isAnnounced) return;

        // Dismissed and shown again in the meantime: the region of this showing waits for a paint of its own.
        if (showing != _showing)
        {
            await HandleDelayedAnnouncement();
            return;
        }

        _isAnnounced = true;

        StateHasChanged();
    }

    // Of the two renders that are not interactive, the framework says which one it is - a static render has no render
    // mode, a prerender has the one of the interactive render that follows it.
    private bool IsRenderedStatically() => IsStaticRender(_js) && AssignedRenderMode is null;



    private bool _HasTitle => TitleTemplate is not null || Title.HasValue();

    // The title is written out by hand rather than in the markup because the element it is rendered as is the
    // consumer's to choose: a plain div by default, a heading where the message is a part of the page a reader
    // should be able to jump to. The fragment is held in a field rather than rebuilt per render, so the diff
    // keeps being handed the same delegate and leaves the region alone until something in it actually changes.
    private void RenderTitle(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, TitleElement.HasValue() ? TitleElement! : "div");
        builder.AddAttribute(1, "style", Styles?.Title);
        builder.AddAttribute(2, "class", $"bit-msg-ttl {Classes?.Title}");
        builder.AddAttribute(3, "id", $"{_Id}-ttl");

        if (TitleTemplate is not null)
        {
            builder.AddContent(4, TitleTemplate);
        }
        else
        {
            builder.AddContent(5, Title);
        }

        builder.CloseElement();
    }

    // A cap only holds where the content is allowed to wrap in the first place; on a single line the message
    // already clips itself to one.
    private bool _HasMaxLines => Multiline && MaxLines is > 0;

    // Something can be folded away either because the message is held to one line, or because it is held to a
    // number of them.
    private bool _CanFold => Truncate && (Multiline is false || _HasMaxLines);

    // The button is only worth rendering where the fold actually hides something - a short text that fits would
    // be handed a control that unfolds nothing - and it stays while the message is unfolded, so it can be folded
    // back. Until the browser has measured, the button is rendered.
    private bool _HasExpander => _CanFold && (_isClipped is not false || Expanded);

    // Expanded only means anything where there is something folded away to unfold, so it is read through
    // the same condition that decides whether the expander button renders at all.
    private bool _IsExpanded => _HasExpander && Expanded;

    // The cap holds until the reader unfolds it, and there is nothing to unfold it with unless Truncate
    // asked for the button, so a capped message without one stays capped.
    private bool _IsClamped => _HasMaxLines && _IsExpanded is false;

    // A message reflows only where it would neither fold nor wrap already: Truncate is the other answer to a line
    // that does not fit, and the one the consumer asked for by name.
    private bool _CanReflow => AutoMultiline && Multiline is false && Truncate is false;

    // The browser has measured the single line and found it too short for what is on it.
    private bool _IsReflowed => _CanReflow && _isClipped is true;

    // The layout a message is drawn in: the one it asked for, or the one it had to take on to fit its content.
    private bool _IsMultiline => Multiline || _IsReflowed;

    // Two class names too many for the markup to piece together in an attribute of its own.
    private string _ContentClass => $"bit-msg-cnt{(_IsMultiline ? " bit-msg-mcn" : "")}{(_IsClamped ? " bit-msg-clp" : "")}";

    // The actions of a single-line message are level with the round buttons where it has any, folded or not.
    private string _ActionsClass => $"bit-msg-act{(_IsMultiline ? " bit-msg-mac" : _HasExpander || _IsDismissable ? " bit-msg-abt" : "")}";

    // A title sits on the same line as the content unless the message has room for a second line. The row
    // layout is only opted into when there is actually a title, so a message without one renders as before.
    private bool _IsTitleInline => _HasTitle && _IsMultiline is false && _IsExpanded is false;

    // A dismiss button is worth rendering as soon as pressing it would do something: either it is reported to
    // someone, or the message takes itself off the page.
    private bool _IsDismissable => OnDismiss.HasDelegate || Dismissible;

    // The message only hides itself where its dismissal was handed to it - through the parameter that asks for it,
    // or through a binding that follows it. Everything else keeps the previous contract, where OnDismiss reports
    // the dismissal and its owner decides what to do about it.
    private bool _OwnsDismissal => Dismissible || DismissedChanged.HasDelegate;

    // Whether dismissing would do anything at all: it is reported to someone, or the message takes itself off the
    // page. Rendering the dismiss button is the narrower question - a message driven through a Dismissed binding
    // alone is taken off the page from outside and needs no button of its own, yet its countdown and its Escape
    // key still have something to do.
    private bool _CanDismiss => _IsDismissable || _OwnsDismissal;

    private bool _HasAutoDismiss => _CanDismiss && Disabled is false && AutoDismissTime is { } delay && delay > TimeSpan.Zero;

    private bool _HandlesEscape => DismissOnEscape && _CanDismiss && Disabled is false;

    // The Escape that dismisses the message is claimed on its root (see Utils.claimEscape), so a dialog the message
    // sits in does not close on the same press - but only while the message's own handler is the one listening: a
    // keydown handler written on the component replaces it, and dismisses nothing.
    private string? _EscapeClaim => _HandlesEscape
                                    && HtmlAttributes.TryGetValue("onkeydown", out var handler)
                                    && ReferenceEquals(handler, _onRootKeyDown) ? "claim" : null;

    // There is nothing to count down where nothing is counting down, so the bar follows the countdown itself
    // rather than the parameter that asks for it.
    private bool _ShowsAutoDismissProgress => ShowAutoDismissProgress && _HasAutoDismiss;

    // The text is held back only while a delayed announcement was asked for and the render that puts the live
    // region on the page has not happened yet.
    private bool _IsAnnounced => DelayedAnnouncement is false || _isAnnounced;

    private string? _AutoDismissDuration => _ShowsAutoDismissProgress
        ? $"animation-duration:{AutoDismissTime!.Value.TotalMilliseconds.ToString(CultureInfo.InvariantCulture)}ms"
        : null;

    // Every message on a page has the same "Dismiss" and the same "Expand" on its buttons, which is nothing to
    // tell them apart by. Where the message has a title of its own the buttons borrow it as their description, so
    // each of them is announced as the one belonging to that message.
    private string? _ButtonDescribedBy => _HasTitle ? $"{_Id}-ttl" : null;

    private string _ExpanderLabel => Expanded ? CollapseAriaLabel : ExpandAriaLabel;

    // The focus has to have somewhere to land before it can be moved there, and a div is not focusable of its own
    // accord. An explicit TabIndex is left alone - it was put there on purpose.
    private string? _TabIndex => TabIndex ?? (AutoFocus ? "-1" : null);

    // A name turns the message into something a screen reader can announce as one unit and step over as one,
    // which is what a group is for. Without a name there is nothing to announce, and an unnamed group would only
    // add a boundary to walk in and out of, so the root stays a plain div.
    private bool _HasRootName => _AriaLabel.HasValue() || _HasTitle;

    private string? _AriaLabel => ResolveAriaLabel();

    // Everything the message writes on its root is written after the splatted attributes, and an attribute
    // written after the splat replaces what the splat put there, null included - which would quietly wipe an
    // aria attribute a consumer had put on the component. So what was written on the component itself is handed
    // back out where there was one, however it was cased: it was put there on purpose, and it wins - a null or a false
    // included, which is how a page opts out of one of them.
    private string? RootAttribute(string name, string? value) => TryGetSplattedAttribute(name, out var written) ? written : value;

    private string? _RootRole => RootAttribute("role", _HasRootName ? "group" : null);

    // An explicit label wins; otherwise the title of the message is the name of the group, the way the heading
    // of a section names the section.
    private string? _RootLabelledBy
        => RootAttribute("aria-labelledby", (_AriaLabel.HasValue() is false && _HasTitle) ? $"{_Id}-ttl" : null);

    // A description is only ever read out where the focus lands on the thing it describes, so the message points
    // at its own text only while the focus can land on it at all. Without it, a reader taken to the message by
    // AutoFocus - or landing on it by Tab - is handed a named group and told nothing of what is inside it, since
    // a live region is announced when it changes rather than when it is reached.
    private string? _RootDescribedBy => RootAttribute("aria-describedby", _TabIndex is not null ? $"{_Id}-cnt" : null);



    // The pointer, focus and keyboard listeners go into the splatted attributes rather than into the markup
    // so that a message needing neither the hold nor the shortcut renders without them at all: an
    // always-present mouseenter would turn every hover of every message into a round trip on a Server circuit.
    private void RegisterInteractionHandlers()
    {
        if (_HasAutoDismiss)
        {
            AddHandler("onpointerenter", _onPointerEnter);
            AddHandler("onpointerleave", _onPointerLeave);
            AddHandler("onfocusin", _onFocusIn);
            AddHandler("onfocusout", _onFocusOut);
        }

        if (_HandlesEscape)
        {
            AddHandler("onkeydown", _onRootKeyDown);
        }
    }

    private void AddHandler(string name, object handler)
    {
        // A handler written on the component itself wins - it was put there on purpose.
        if (HtmlAttributes.ContainsKey(name)) return;

        HtmlAttributes[name] = handler;
    }

    // A dismissed message is not on the page any more, and a re-shown one is a new sighting of it, so the countdown
    // it may carry starts over rather than picking up where the previous showing left off.
    private void HandleDismissedChanged()
    {
        StopAutoDismiss();

        // A message that is not on the page has no pointer over it and no focus inside it, and nothing is going to
        // report that it left: the holds are dropped here so a re-shown message does not start out held forever.
        _isPointerOver = false;
        _isFocusInside = false;
        _isPausedByApi = false;
        _isAutoDismissPaused = false;
        ReleaseAutoDismissGate();

        _armedAutoDismissTime = null;
        _autoFocusDone = false;
        _isAnnounced = false;
        _showing++;
    }

    private void ArmAutoDismiss()
    {
        var delay = (_CanDismiss && Disabled is false && Dismissed is false) ? AutoDismissTime : null;

        if (delay is not { } value || value <= TimeSpan.Zero)
        {
            StopAutoDismiss();
            _armedAutoDismissTime = null;
            return;
        }

        // Re-arming on every parameter set would restart the countdown whenever the parent re-renders, and
        // would revive one the reader has already dismissed, so it is only (re)started when the requested
        // duration itself changes.
        if (_armedAutoDismissTime == value) return;

        // A countdown that replaces one already under way is a second countdown, and the bar drawing it has to
        // be handed an element of its own. The very first one is not: it is the one the message was rendered
        // with, and counting it would leave the markup a generation behind what this field says.
        StartAutoDismiss(value, restart: _armedAutoDismissTime is not null);
    }

    private void StartAutoDismiss(TimeSpan value, bool restart)
    {
        StopAutoDismiss();

        if (restart) _autoDismissGeneration++;

        _armedAutoDismissTime = value;
        _autoDismissCts = new CancellationTokenSource();
        _ = AutoDismissAsync(value, _autoDismissCts.Token);
    }

    // Sends the countdown round again from the beginning, for the same length of time it was armed for.
    private void RestartAutoDismiss()
    {
        if (_armedAutoDismissTime is not { } value) return;
        if (_CanDismiss is false || Disabled || Dismissed) return;

        StartAutoDismiss(value, restart: true);

        // The bar is keyed on the countdown it draws, so it is only wound back up by a render - and the dismissal
        // this came out of is not one the component was already going to do.
        if (_ShowsAutoDismissProgress) _ = InvokeAsync(StateHasChanged);
    }

    // Stops the running countdown but keeps the duration it was started for, which is what tells a later
    // parameter set that this message has had its countdown and is not owed another one.
    private void StopAutoDismiss()
    {
        // The holds are left alone: the pointer being over the message and the focus being inside it are facts
        // about the page rather than about this countdown, and they are just as true of the next one. What clears
        // them is the message going away, where no mouseleave is ever coming to do it (see HandleDismissedChanged).
        if (_autoDismissCts is null) return;

        _autoDismissCts.Cancel();
        _autoDismissCts.Dispose();
        _autoDismissCts = null;
    }

    private async Task AutoDismissAsync(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            var remaining = delay;

            while (remaining > TimeSpan.Zero)
            {
                // A held countdown stops spending, so it waits on the resume rather than on the clock: a hold
                // lasts as long as the reader likes, and waking four times a second to find it still on is
                // waking for nothing. A hold with no gate to wait on falls through to the step below.
                if (_isAutoDismissPaused && _autoDismissResume is { } resume)
                {
                    await resume.Task.WaitAsync(ct);

                    continue;
                }

                var step = remaining < _AutoDismissTick ? remaining : _AutoDismissTick;

                await Task.Delay(step, ct);

                // The step is what tells a hold that went up during it from one that did not: a step spent under
                // a hold is not spent at all.
                if (_isAutoDismissPaused is false) remaining -= step;
            }

            if (ct.IsCancellationRequested || IsDisposed || _CanDismiss is false) return;

            await InvokeAsync(() => DismissAsync(BitMessageDismissReason.AutoDismiss));
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            // The countdown is started rather than awaited, so an exception thrown by the dismissal it triggers -
            // out of OnDismissing, or out of OnDismiss - has no caller to surface on and would be left unobserved.
            // It is handed to the component's error boundary instead, the way an exception out of a click handler is -
            // unless the component is already gone, where there is no longer a boundary to hand it to.
            if (IsDisposed is false) await DispatchExceptionAsync(ex);
        }
    }

    private async Task DismissAsync(BitMessageDismissReason reason)
    {
        // OnDismissing is awaited, so a second press of the button - or a countdown running out while a
        // confirmation prompt is still open - would otherwise start a dismissal of its own alongside the first.
        if (Dismissed || _isDismissing) return;

        _isDismissing = true;

        try
        {
            if (OnDismissing.HasDelegate)
            {
                var args = new BitMessageDismissArgs(reason);

                await OnDismissing.InvokeAsync(args);

                if (args.Cancel)
                {
                    // A refused countdown has still spent all of its time, and its bar has run all the way down
                    // while the message it belongs to is still on the page. Refusing is keeping the message, not
                    // taking its countdown away, so the countdown is wound back up and given another round.
                    if (reason is BitMessageDismissReason.AutoDismiss) RestartAutoDismiss();

                    return;
                }
            }

            StopAutoDismiss();

            if (_OwnsDismissal)
            {
                await AssignDismissed(true);

                // The dismissal can come from the countdown or from a call of its own, neither of which is a render
                // the component was already going to do, so the re-render is asked for rather than assumed. It goes
                // through the dispatcher so a call from off the render loop is safe.
                await InvokeAsync(StateHasChanged);
            }

            await OnDismiss.InvokeAsync();
        }
        finally
        {
            _isDismissing = false;
        }
    }

    private void HandlePointerEnter(PointerEventArgs e)
    {
        if (IsHoveringPointer(e) is false) return;

        _isPointerOver = true;

        RefreshAutoDismissHold();
    }

    private void HandlePointerLeave(PointerEventArgs e)
    {
        if (IsHoveringPointer(e) is false) return;

        _isPointerOver = false;

        RefreshAutoDismissHold();
    }

    // A touch is a tap, not a hover: the pointer is created at the tap and destroyed at the end of it, and a
    // browser sending the compatibility mouse events of that tap never takes them back. A message tapped once
    // would be left holding its countdown for good, so only the pointers that can genuinely rest on the message
    // - a mouse or a pen - are allowed to hold it. The hover styles are gated the same way in CSS.
    private static bool IsHoveringPointer(PointerEventArgs e) => e.PointerType is not "touch";

    private void HandleFocusIn()
    {
        _isFocusInside = true;

        RefreshAutoDismissHold();
    }

    private void HandleFocusOut()
    {
        _isFocusInside = false;

        RefreshAutoDismissHold();
    }

    // The pointer leaving a message the focus is still inside of is not a reason to let the countdown go, so the
    // hold lasts as long as any one of the three reasons for it does. The bar that draws the countdown is held by
    // the same flag, so the two never disagree about how much time is left - and a call from outside the render
    // loop has to ask for the render that shows it, which the pointer and focus listeners would have got for free.
    private void RefreshAutoDismissHold()
    {
        var paused = _isPointerOver || _isFocusInside || _isPausedByApi || _IsPageHeld || _IsPagePending;

        if (_isAutoDismissPaused == paused) return;

        // The gate goes up before the flag that sends the countdown to it, and comes down after the flag that
        // sends it on its way, so the countdown never finds itself held with nothing left to wait on.
        if (paused)
        {
            _autoDismissResume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _isAutoDismissPaused = true;
        }
        else
        {
            _isAutoDismissPaused = false;
            ReleaseAutoDismissGate();
        }

        // The flag is what the countdown task reads, and it has just been written. The render is only owed to the
        // bar that draws the countdown, so a message without one is not re-rendered on every hover of it.
        if (IsDisposed || _ShowsAutoDismissProgress is false) return;

        _ = InvokeAsync(StateHasChanged);
    }

    // The page-level reasons are read through the parameters that asked for them rather than off the flags alone,
    // since the subscription outlives a PauseOnPageHidden or a PauseOnWindowBlur that is turned off again.
    private bool _IsPageHeld => (PauseOnPageHidden && _isPageHidden) || (PauseOnWindowBlur && _isWindowBlurred);

    // Whether the page is still being asked if it is hidden, for a message that asked for either page-level hold.
    private bool _IsPagePending => _isPageVisibilityPending && (PauseOnPageHidden || PauseOnWindowBlur);

    private Task HandlePageVisibilityChange(bool hidden)
    {
        return InvokeAsync(() =>
        {
            _isPageHidden = hidden;

            RefreshAutoDismissHold();
        });
    }

    private Task HandleWindowFocusChange(bool blurred)
    {
        return InvokeAsync(() =>
        {
            _isWindowBlurred = blurred;

            RefreshAutoDismissHold();
        });
    }

    // Lets go of a countdown waiting on the gate, and leaves nothing behind for the next hold to trip over.
    private void ReleaseAutoDismissGate()
    {
        Interlocked.Exchange(ref _autoDismissResume, null)?.TrySetResult();
    }

    // Only meaningful together with Truncate, and it goes through the same assignment the expander button does,
    // so a binding on Expanded follows a call just as it follows a press of the button.
    private async Task SetExpandedAsync(bool expanded)
    {
        if (Expanded == expanded) return;

        await AssignExpanded(expanded);

        await InvokeAsync(StateHasChanged);
    }

    private async Task ToggleExpand()
    {
        if (Disabled) return;

        await AssignExpanded(Expanded is false);
    }

    private async Task HandleOnDismiss()
    {
        if (Disabled) return;

        await DismissAsync(BitMessageDismissReason.Button);
    }

    private async Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        if (_HandlesEscape is false) return;
        // "Esc" is what the older browsers report for the same key.
        if (e.Key is not ("Escape" or "Esc")) return;

        // Taken before anything else is decided, so the answer sent for this key is gone before the next one's comes in.
        var foreign = _escapeVerdict.Take();

        // Only the plain key, the one the root claims from a surface the message sits in (see _EscapeClaim): with a
        // modifier the press is that surface's, so it does not dismiss the message as well. Nor does one that a
        // component or a surface inside the message took first, which the browser has said so of (_OnEscapeVerdict).
        if (e.ShiftKey || e.CtrlKey || e.AltKey || e.MetaKey) return;
        if (foreign) return;

        await DismissAsync(BitMessageDismissReason.Escape);
    }

    // Written alongside the role rather than in place of it: an explicit aria-live is what an assistive technology
    // reads first, so it overrides the urgency the role implies while leaving the role itself where it was.
    private string? GetPoliteness() => Politeness switch
    {
        BitPoliteness.Off => "off",
        BitPoliteness.Polite => "polite",
        BitPoliteness.Assertive => "assertive",
        _ => null
    };

    private string? GetTextRole()
    {
        if (Role.HasValue()) return Role;

        // Only the colors that carry urgency interrupt the screen reader; the rest are announced politely.
        return Color is BitColor.Warning or BitColor.SevereWarning or BitColor.Error ? "alert" : "status";
    }

    private string? GetIconCss() => BitIconInfo.GetCss(Icon, GetIconName());

    private string GetIconName() => IconName ?? _IconMap[Color ?? BitColor.Info];



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        StopAutoDismiss();

        if (_pageVisibility is not null)
        {
            _pageVisibility.OnChange -= HandlePageVisibilityChange;
            _pageVisibility.OnWindowFocusChange -= HandleWindowFocusChange;
            _pageVisibility = null;
        }

        if (_observedReflow is not null)
        {
            try
            {
                await _js.BitMessageDispose(UniqueId);
            }
            catch (JSDisconnectedException) { } // the circuit is gone, and the observer with it
            catch (JSException) { } // the .NET reference below is released regardless
        }

        if (_escapeWatched)
        {
            try
            {
                await _js.BitUtilsUnwatchEscapeClaim(UniqueId);
            }
            catch (JSDisconnectedException) { } // the circuit is gone, and the listener with it
            catch (JSException) { } // the .NET reference below is released regardless
        }

        _dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }



    private static readonly Dictionary<BitColor, string> _IconMap = new()
    {
        [BitColor.Primary] = "Info",
        [BitColor.Secondary] = "Info",
        [BitColor.Tertiary] = "Info",
        [BitColor.Info] = "Info",
        [BitColor.Success] = "Completed",
        [BitColor.Warning] = "Warning",
        [BitColor.SevereWarning] = "WarningSolid",
        [BitColor.Error] = "ErrorBadge",
        [BitColor.PrimaryBackground] = "Info",
        [BitColor.SecondaryBackground] = "Info",
        [BitColor.TertiaryBackground] = "Info",
        [BitColor.PrimaryForeground] = "Info",
        [BitColor.SecondaryForeground] = "Info",
        [BitColor.TertiaryForeground] = "Info",
        [BitColor.PrimaryBorder] = "Info",
        [BitColor.SecondaryBorder] = "Info",
        [BitColor.TertiaryBorder] = "Info"
    };
}
