using System.Globalization;
using Microsoft.AspNetCore.Components.Forms;

namespace Bit.BlazorUI;

/// <summary>
/// Buttons enable users to take actions with a single tap. They're commonly used in forms, dialog panels, and specialized for tasks like navigation or repeated actions.
/// </summary>
public partial class BitButton : BitComponentBase
{
    private int _clickId;
    private string? _rel;
    private bool _autoFocus;
    private bool _dragging;
    private bool _showLoading;
    private bool _draggableEnabled;
    private bool _resetDragPosition;
    // The box the button was last positioned in: its container, the viewport, or none while it does not float.
    private bool? _floatsInContainer;
    // The element the drag script was last handed.
    private string? _draggableElementId;
    private BitButtonType _buttonType;
    private BitInPageHref? _inPageHref;
    private CancellationTokenSource? _loadingDelayCts;
    private DotNetObjectReference<BitButton>? _dotnetObj;



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// The EditContext, which is set if the button is inside an <see cref="EditForm"/>.
    /// The value is coming from the cascading value provided by the EditForm.
    /// </summary>
    [CascadingParameter] public EditContext? EditContext { get; set; }

    /// <summary>
    /// Gets or sets the cascading parameters for the button component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple button components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitButtonParams.ParamName)]
    public BitButtonParams? CascadingParameters { get; set; }



    /// <summary>
    /// Keeps the disabled button focusable and discoverable by screen readers, rendering <c>aria-disabled</c> instead of the
    /// native <c>disabled</c> attribute when <see cref="BitComponentBase.Disabled"/> is true, preserving a consistent tab order.
    /// Set it to false to render the native <c>disabled</c> attribute and remove the button from the tab order.
    /// </summary>
    [Parameter] public bool AllowDisabledFocus { get; set; } = true;

    /// <summary>
    /// Detailed description of the button for the benefit of screen readers (rendered into <c>aria-describedby</c>).
    /// </summary>
    /// <remarks>
    /// It is rendered as visually hidden text beside the button and read after its name, not as part of it.
    /// An <c>aria-describedby</c> written on the component by hand is kept and this description is added to it,
    /// since the attribute is a list of ids.
    /// </remarks>
    [Parameter] public string? AriaDescription { get; set; }

    /// <summary>
    /// If true, adds an <c>aria-hidden</c> attribute instructing screen readers to ignore the button.
    /// </summary>
    [Parameter] public bool AriaHidden { get; set; }

    /// <summary>
    /// If true, the button automatically receives focus when the page renders (rendered as the <c>autofocus</c> attribute).
    /// </summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// If true, enters the loading state automatically while awaiting the OnClick event and prevents subsequent clicks by default.
    /// </summary>
    [Parameter] public bool AutoLoading { get; set; }

    /// <summary>
    /// The type of the button element; defaults to <c>submit</c> inside an <see cref="EditForm"/> otherwise <c>button</c>.
    /// </summary>
    [Parameter] public BitButtonType? ButtonType { get; set; }

    /// <summary>
    /// The content of primary section of the button.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the button.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitButtonClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the button.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Button-*</c> color variables (the disabled and focus colors included);
    /// left unset, the button is primary unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The value of the <c>download</c> attribute of the link rendered by the button when <see cref="Href"/> is provided.
    /// Instructs the browser to download the linked resource instead of navigating to it, using the provided value as the file name.
    /// </summary>
    [Parameter] public string? Download { get; set; }

    /// <summary>
    /// Makes the Float/FloatAbsolute button draggable on the page; ignored when neither is set.
    /// </summary>
    /// <remarks>
    /// The button can also be moved from the keyboard while it has the focus - the arrow keys move it by a
    /// step and Shift with an arrow by a coarser one - so the repositioning is not dragging-only
    /// (WCAG 2.2 SC 2.5.7). The click that ends a drag is swallowed, so <see cref="OnClick"/> is raised by a
    /// press and not by a move. A move is kept inside the box the button is positioned in - the viewport for
    /// <see cref="Float"/>, the container for <see cref="FloatAbsolute"/> - and holds until the anchor
    /// changes, while the button is not draggable any more too: setting <see cref="FloatPosition"/> or
    /// <see cref="FloatOffset"/> again drops it, and so does turning the floating off or switching between
    /// <see cref="Float"/> and <see cref="FloatAbsolute"/>.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Draggable { get; set; }

    /// <summary>
    /// Preserves the foreground color of the button through hover and focus.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FixedColor { get; set; }

    /// <summary>
    /// Enables floating behavior for the button, allowing it to be positioned relative to the viewport.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Float { get; set; }

    /// <summary>
    /// Enables floating behavior for the button, allowing it to be positioned relative to its container.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FloatAbsolute { get; set; }

    /// <summary>
    /// Specifies the offset of the floating button.
    /// </summary>
    /// <remarks>
    /// Any CSS length (<c>1rem</c>, <c>5%</c>, a <c>calc()</c>), or a bare number, which is read as pixels.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    [CallOnSet(nameof(OnSetFloatAnchor))]
    public string? FloatOffset { get; set; }

    /// <summary>
    /// Specifies the position of the floating button.
    /// </summary>
    [Parameter, ResetClassBuilder]
    [CallOnSet(nameof(OnSetFloatAnchor))]
    public BitPosition? FloatPosition { get; set; }

    /// <summary>
    /// The id of the form element that the button is associated with (rendered as the <c>form</c> attribute).
    /// Allows a submit/reset button to be placed outside of its form element.
    /// </summary>
    [Parameter] public string? FormId { get; set; }

    /// <summary>
    /// Expand the button width to 100% of the available width.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// Fills the button with a gradient instead of a flat color.
    /// </summary>
    /// <remarks>
    /// The value is painted as the <c>background-image</c> of the button, so anything a <c>background-image</c> accepts
    /// is accepted here - a <c>linear-gradient</c>, a <c>radial-gradient</c>, a <c>conic-gradient</c>, or several of them
    /// layered over each other. It covers the whole box, the border included, and the background color stays under it
    /// as the fallback wherever the gradient is transparent.
    /// <br />
    /// A gradient is a fill, and the Fill variant is the only one that has one: the Outline and Text variants draw their
    /// label in the role's color over the page, which a fill would hide, so they ignore it. The label keeps the
    /// on-color of the Fill variant (the <see cref="Color"/>'s, or the <c>--bit-Button-*color</c> variables'), so check
    /// its contrast against both ends of the gradient.
    /// <br />
    /// The hover and pressed backgrounds would be hidden under the gradient, so the pointer states wash it with the
    /// button's own foreground instead. A disabled button drops it for its disabled fill, and so does a forced-colors
    /// palette, which paints the button as a native one. It wins over the background and border color variables, which
    /// restyle the default fill and not a chosen one.
    /// <br />
    /// The value has to be one CSS value: one holding a semicolon or a brace outside its brackets and strings (which would
    /// add declarations of its own to the button's style) is ignored, and the button keeps its flat fill.
    /// </remarks>
    [Parameter, ResetClassBuilder, ResetStyleBuilder]
    public string? Gradient { get; set; }

    /// <summary>
    /// The value of the href attribute of the link rendered by the button. If provided, the component will be rendered as an anchor tag instead of button.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetHrefRelAndTarget))]
    public string? Href { get; set; }

    /// <summary>
    /// Gets or sets the icon to display using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="IconName"/> instead.
    /// </remarks>
    /// <example>
    /// Bootstrap: OnIcon="BitIconInfo.Bi("gear-fill")"
    /// FontAwesome: Icon="BitIconInfo.Fa("solid house")"
    /// Custom CSS: Icon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.Emoji</c>).
    /// <br />
    /// Browse available names in <c>BitIconName</c> of the <c>Bit.BlazorUI.Icons</c> nuget package or the gallery:
    /// <see href="https://blazorui.bitplatform.dev/iconography"/>.
    /// <br />
    /// For external icon libraries, use <see cref="Icon"/> instead.
    /// </remarks>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// Determines that only the icon should be rendered.
    /// </summary>
    /// <remarks>
    /// The text stays as screen-reader-only content, so the button keeps the accessible name the label gave it
    /// instead of becoming a nameless icon. Setting <see cref="BitComponentBase.AriaLabel"/> (or an <c>aria-labelledby</c>) names
    /// the button explicitly and replaces it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool IconOnly { get; set; }

    /// <summary>
    /// Gets or sets the position of the icon relative to the component's content.
    /// </summary>
    /// <remarks>
    /// Only <see cref="BitPlacement.Start"/> and <see cref="BitPlacement.End"/> mean anything here, and they
    /// follow the reading direction: Start puts the icon before the content in an LTR component and after it
    /// in an RTL one. Every other placement leaves the icon where Start would put it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? IconPlacement { get; set; }

    /// <summary>
    /// The custom template to render in place of the icon of the button, which takes precedence over
    /// <see cref="Icon"/>, <see cref="IconName"/> and <see cref="IconUrl"/>.
    /// </summary>
    /// <remarks>
    /// Use it for an icon an icon font cannot carry, an inline SVG most of the time. It renders in the icon's own slot,
    /// so it keeps the icon's place, <see cref="IconPlacement"/> and the square (or, <see cref="Rounded"/>, round) shape
    /// of an <see cref="IconOnly"/> button or of one with no text, gets the <c>Icon</c> class/style of
    /// <see cref="Classes"/> and <see cref="Styles"/>, and is hidden from assistive technologies just as the icon is
    /// while the button has a name of its own (text that renders something, an
    /// <see cref="BitComponentBase.AriaLabel"/>, an aria-label or an aria-labelledby). With none of them the template is
    /// left exposed, so an SVG with <c>role="img"</c> and an <c>aria-label</c> (or a <c>&lt;title&gt;</c>) names the
    /// button. Its font size is the icon size, so an SVG sized <c>1em</c> (or with no size of its own) is drawn as big as
    /// the icon it replaces, and <c>currentColor</c> follows the button's foreground through every state.
    /// </remarks>
    [Parameter] public RenderFragment? IconTemplate { get; set; }

    /// <summary>
    /// The url of the custom icon to render inside the button.
    /// </summary>
    [Parameter] public string? IconUrl { get; set; }

    /// <summary>
    /// Determines whether the button is in loading mode or not.
    /// </summary>
    /// <remarks>
    /// The spinner is stacked over the content rather than replacing it, so the box keeps the size and the
    /// accessible name it had before the click. The button renders <c>aria-busy</c>, and - unless
    /// <see cref="Reclickable"/> is set - <c>aria-disabled</c> too, since the click is refused.
    /// </remarks>
    [Parameter, ResetClassBuilder, TwoWayBound]
    public bool Loading { get; set; }

    /// <summary>
    /// The delay in milliseconds before the spinner appears after the button enters the loading state.
    /// </summary>
    /// <remarks>
    /// An operation that finishes inside the delay never shows a spinner at all, which is what keeps a fast
    /// action from flashing one. The state itself is not delayed: the click is blocked and <c>aria-busy</c> is
    /// rendered as soon as the loading starts, whatever this is set to.
    /// </remarks>
    [Parameter] public int LoadingDelay { get; set; }

    /// <summary>
    /// The loading label text to show next to the spinner icon.
    /// </summary>
    /// <remarks>
    /// It is also announced by assistive technologies when the loading starts, from a live region beside the
    /// button, so that it is heard as a change of state instead of changing the name of the button itself.
    /// </remarks>
    [Parameter] public string? LoadingLabel { get; set; }

    /// <summary>
    /// The position of the loading Label in regards to the spinner icon.
    /// </summary>
    /// <remarks>
    /// Only Top, Bottom, Start and End are meaningful here; the physical pair and the two combined values
    /// fall back to the default.
    /// </remarks>
    [Parameter] public BitPlacement LoadingLabelPlacement { get; set; } = BitPlacement.End;

    /// <summary>
    /// The custom template used to replace the default spinner and loading label inside the button in the loading state.
    /// </summary>
    /// <remarks>
    /// Like the spinner it replaces, it is hidden from assistive technologies: the content stacked underneath it
    /// keeps the button's accessible name while it works. Use <see cref="LoadingLabel"/> for what should be
    /// announced when the loading starts.
    /// </remarks>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// Keeps each line of the button's text on a single line and ends it with an ellipsis where it does not fit.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool NoWrap { get; set; }

    /// <summary>
    /// Raised when the button is clicked; receives a bool indicating the current loading state.
    /// </summary>
    [Parameter] public EventCallback<bool> OnClick { get; set; }

    /// <summary>
    /// The content of the primary section of the button (alias of the ChildContent).
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? PrimaryTemplate { get; set; }

    /// <summary>
    /// Enables re-clicking while the button is in the loading state.
    /// </summary>
    /// <remarks>
    /// A loading button that takes the click is still an available control, so it keeps the pointer cursor and
    /// is not reported as <c>aria-disabled</c> the way a loading one that refuses the click is. The re-click only
    /// raises <see cref="OnClick"/>: with <see cref="AutoLoading"/>, the state stays as it is until the run the
    /// last click started has ended.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Reclickable { get; set; }

    /// <summary>
    /// Sets the <c>rel</c> attribute for link-rendered buttons when <see cref="Href"/> is a non-anchor URL; ignored for empty or hash-only hrefs.
    /// The <c>rel</c> attribute specifies the relationship between the current document and the linked document.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetHrefRelAndTarget))]
    public BitLinkRels? Rel { get; set; }

    /// <summary>
    /// Renders the button with fully rounded (pill shaped) corners, and an icon-only one as a circle.
    /// </summary>
    /// <remarks>
    /// It wins over <c>--bit-Button-radius</c>, set on the button or on an ancestor: the variable restyles the
    /// default corner, not a rounded one.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Rounded { get; set; }

    /// <summary>
    /// The custom template for the secondary section of the button.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public RenderFragment? SecondaryTemplate { get; set; }

    /// <summary>
    /// The text of the secondary section of the button.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? SecondaryText { get; set; }

    /// <summary>
    /// Sets the preset size for typography and padding of the button.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Button-*</c> size variables (padding, min-height, gap, font, icon and
    /// spinner sizes); left unset, the button is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// If true, stops the click event from bubbling up to the parent elements.
    /// </summary>
    [Parameter] public bool StopPropagation { get; set; }

    /// <summary>
    /// Custom inline styles for different parts of the button.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitButtonClassStyles? Styles { get; set; }

    /// <summary>
    /// Specifies target attribute of the link when the button renders as an anchor (by providing the Href parameter).
    /// When set to <c>_blank</c> and no opener-related <see cref="Rel"/> is provided, <c>noopener</c> is added to the rel attribute automatically for security.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetHrefRelAndTarget))]
    public string? Target { get; set; }

    /// <summary>
    /// The tooltip to show when the mouse is placed on the button.
    /// </summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// The visual variant of the button.
    /// </summary>
    [Parameter, ResetClassBuilder, ResetStyleBuilder]
    public BitVariant? Variant { get; set; }



    /// <summary>
    /// Gives focus to the root element of the button.
    /// </summary>
    public ValueTask FocusAsync() => RootElement.FocusAsync();



    // The three callbacks the drag script used to invoke, each with the pointer's position. The script no longer
    // calls them: it follows the drag and swallows the click that ends it itself (Draggables.ts), so a drag is no
    // round trip on the server. They stay because they are public, and with them the flag HandleOnClick reads; a
    // caller still invoking them is answered as before. The signatures take the coordinates for the same reason they
    // always did: the interop dispatcher matches a call by the number of its arguments.
    [JSInvokable("OnDragStart")]
    public ValueTask _OnDragStart(double x, double y)
    {
        return ValueTask.CompletedTask;
    }

    [JSInvokable("OnDragging")]
    public ValueTask _OnDragging(double x, double y)
    {
        if (IsDisposing) return ValueTask.CompletedTask;

        _dragging = true;

        return ValueTask.CompletedTask;
    }

    [JSInvokable("OnDragEnd")]
    public async ValueTask _OnDragEnd(double x, double y)
    {
        if (IsDisposing) return;

        // The click that ends a drag arrives after the drag does, so the flag that swallows it has to outlive it.
        await Task.Delay(100);

        _dragging = false;
    }



    protected override string RootElementClass => "bit-btn";

    // One registrar each for the class and the style, which add their parts in the order they always had (BitCssParts),
    // rather than a delegate a part that every instance allocated.
    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(((PrimaryTemplate ?? ChildContent) is null && SecondaryText.HasNoValue() && SecondaryTemplate is null) || IconOnly,
                  "bit-btn-ntx");

        parts.Add(SecondaryText.HasValue() || SecondaryTemplate is not null, "bit-btn-hsc");

        parts.Add(_showLoading, "bit-btn-lda");

        parts.Add(Loading && Reclickable is false, "bit-btn-lnc");

        parts.Add(Variant switch
        {
            BitVariant.Fill => "bit-btn-fil",
            BitVariant.Outline => "bit-btn-otl",
            BitVariant.Text => "bit-btn-txt",
            _ => "bit-btn-fil"
        });

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-Button-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-btn"));

        parts.Add(BitCssClasses.Size(Size, "bit-btn"));

        parts.Add(IconPlacement is BitPlacement.End, "bit-btn-eni");

        parts.Add(Rounded, "bit-btn-rnd");

        parts.Add(FixedColor, "bit-btn-fxc");

        parts.Add(FullWidth, "bit-btn-flw");

        // The class carries the layering, the border and the states of a gradient fill, while the gradient itself is
        // the one thing about it the stylesheet cannot know and is written inline (see BuildCssStyle).
        parts.Add(PaintsGradient, "bit-btn-grd");

        parts.Add(NoWrap, "bit-btn-nwr");

        parts.Add(FloatAbsolute ? "bit-btn-fab" : Float ? "bit-btn-ffx" : null);

        // The grab cursor is the only thing that says a floating button can be moved before anyone tries.
        parts.Add(Draggable && (Float || FloatAbsolute), "bit-btn-drg");

        if (Float || FloatAbsolute)
        {
            parts.Add(FloatPosition switch
            {
                BitPosition.TopLeft => "bit-btn-tlf",
                BitPosition.TopCenter => "bit-btn-tcr",
                BitPosition.TopRight => "bit-btn-trg",
                BitPosition.TopStart => "bit-btn-tst",
                BitPosition.TopEnd => "bit-btn-ten",
                BitPosition.CenterLeft => "bit-btn-clf",
                BitPosition.Center => "bit-btn-ctr",
                BitPosition.CenterRight => "bit-btn-crg",
                BitPosition.CenterStart => "bit-btn-cst",
                BitPosition.CenterEnd => "bit-btn-cen",
                BitPosition.BottomLeft => "bit-btn-blf",
                BitPosition.BottomCenter => "bit-btn-bcr",
                BitPosition.BottomRight => "bit-btn-brg",
                BitPosition.BottomStart => "bit-btn-bst",
                BitPosition.BottomEnd => "bit-btn-ben",
                _ => "bit-btn-brg"
            });
        }
    }

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (FloatOffset.HasValue())
        {
            parts.Add($"--bit-Button-float-offset:{NormalizeFloatOffset(FloatOffset!)}");
        }

        // Published as a private variable rather than as an inline background-image, which would outrank the rules
        // that take the gradient away again - a disabled button's and the forced-colors palette's.
        if (PaintsGradient)
        {
            parts.Add($"--bit-btn-grd:{Gradient}");
        }
    }

    // Only the Fill variant has a fill to paint the gradient into; an unset Variant is the Fill one. A value that is not
    // one CSS value paints nothing (see IsSingleCssValue).
    private bool PaintsGradient => Gradient.HasValue()
                                   && Variant is not (BitVariant.Outline or BitVariant.Text)
                                   && IsSingleCssValue(Gradient!);

    // The gradient is written into the style attribute of the root, where a semicolon outside every bracket and string
    // ends the custom property and starts declarations of the value's own on the root - a value carried in from a theme
    // or from user data could pin the button over the whole page. So the value is read the way the CSS tokenizer reads
    // it: a semicolon inside a function (the ";base64" of a data: url) or a string stays part of it, while one at the top
    // level, a brace, a bracket closed that was never opened, a string or a bracket left open, a string broken by a line
    // and a comment (which the tokenizer drops, brackets and all) each mark a value that is not one.
    // An unquoted url( is no function but a url token of its own, read to its first closing bracket whatever brackets and
    // quotes come before it - and one holding a quote, a bracket or a gap is a bad url, whose remnants end at that bracket
    // too. Read as a function, the rest of such a value would be taken for the inside of a string or a bracket the
    // tokenizer never opened, so a url token is read the tokenizer's way (see ReadUrlToken).
    private static bool IsSingleCssValue(string value)
    {
        var depth = 0;
        var quote = '\0';

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];

            if (quote != '\0')
            {
                if (c == '\\') i++;
                else if (c == quote) quote = '\0';
                else if (c is '\n' or '\r' or '\f') return false;

                continue;
            }

            // A name - escapes decoded, so that a url spelled with one (\75 rl) is still a url - and what follows it.
            if (IsCssNameCodePoint(c) || (c == '\\' && IsCssValidEscape(value, i)))
            {
                var isUrl = ReadCssWord(value, i, out i);

                if (isUrl && i + 1 < value.Length && value[i + 1] == '(')
                {
                    var start = i + 2;
                    while (start < value.Length && IsCssWhitespace(value[start])) start++;

                    // A quote after the bracket makes it a plain url() function, whose bracket is counted below.
                    if (start == value.Length || value[start] is not ('"' or '\''))
                    {
                        i = ReadUrlToken(value, start);

                        if (i < 0) return false;
                    }
                }

                continue;
            }

            // A backslash before a line break escapes nothing outside a string; the break is a gap.
            if (c == '\\')
            {
                i++;
                continue;
            }

            switch (c)
            {
                case '"' or '\'':
                    quote = c;
                    break;
                case '(' or '[':
                    depth++;
                    break;
                case ')' or ']':
                    if (--depth < 0) return false;
                    break;
                case ';' when depth == 0:
                    return false;
                // No background-image needs a block, and one left open would swallow the declarations written after it.
                case '{' or '}':
                    return false;
                case '/' when i + 1 < value.Length && value[i + 1] == '*':
                    return false;
            }
        }

        return depth == 0 && quote == '\0';
    }

    // Reads the url token whose contents start at start, and returns the index of the bracket that closes it - or -1 for a
    // bad url, and for one that runs to the end of the value. Stricter than the tokenizer on brackets, braces and comments,
    // which a url seldom holds: a #url( or a @url( is a bracket after a hash or an at-keyword rather than a url token, and
    // reading it this way has it end where the tokenizer ends that bracket too.
    private static int ReadUrlToken(string value, int start)
    {
        var i = start;

        while (i < value.Length)
        {
            var c = value[i];

            if (c == ')') return i;

            if (IsCssWhitespace(c))
            {
                while (i < value.Length && IsCssWhitespace(value[i])) i++;

                return i < value.Length && value[i] == ')' ? i : -1;
            }

            if (c == '\\')
            {
                if (IsCssValidEscape(value, i) is false) return -1;

                i = ReadCssEscape(value, i, out _);
                continue;
            }

            if (c is '"' or '\'' or '(' or '[' or ']' or '{' or '}' || IsCssNonPrintable(c)) return -1;

            if (c == '/' && i + 1 < value.Length && value[i + 1] == '*') return -1;

            i++;
        }

        return -1;
    }

    // Reads the name starting at start - name code points and escapes - and says whether it spells url, ASCII case
    // ignored; end is left on its last character.
    private static bool ReadCssWord(string value, int start, out int end)
    {
        const string url = "url";

        var i = start;
        var length = 0;
        var isUrl = true;

        while (i < value.Length)
        {
            int codePoint;

            if (value[i] == '\\')
            {
                if (IsCssValidEscape(value, i) is false) break;

                i = ReadCssEscape(value, i, out codePoint);
            }
            else if (IsCssNameCodePoint(value[i]))
            {
                codePoint = value[i];
                i++;
            }
            else
            {
                break;
            }

            isUrl = isUrl && length < url.Length && (codePoint | 0x20) == url[length];
            length++;
        }

        end = i - 1;

        return isUrl && length == url.Length;
    }

    // Reads the escape at start (a backslash, then up to six hex digits and one whitespace after them, or any other
    // character) and returns the index after it.
    private static int ReadCssEscape(string value, int start, out int codePoint)
    {
        var i = start + 1;

        if (i == value.Length)
        {
            codePoint = 0xFFFD;
            return i;
        }

        if (char.IsAsciiHexDigit(value[i]) is false)
        {
            codePoint = value[i];
            return i + 1;
        }

        codePoint = 0;

        for (var digits = 0; digits < 6 && i < value.Length && char.IsAsciiHexDigit(value[i]); digits++, i++)
        {
            var digit = value[i];
            codePoint = codePoint * 16 + (digit <= '9' ? digit - '0' : (digit | 0x20) - 'a' + 10);
        }

        if (i < value.Length && IsCssWhitespace(value[i]))
        {
            i += value[i] == '\r' && i + 1 < value.Length && value[i + 1] == '\n' ? 2 : 1;
        }

        return i;
    }

    private static bool IsCssValidEscape(string value, int i)
        => value[i] == '\\' && (i + 1 == value.Length || value[i + 1] is not ('\n' or '\r' or '\f'));

    private static bool IsCssNameCodePoint(char c)
        => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' || c >= 0x80;

    private static bool IsCssWhitespace(char c) => c is ' ' or '\t' or '\n' or '\r' or '\f';

    private static bool IsCssNonPrintable(char c) => c is <= '\u0008' or '\u000B' or (>= '\u000E' and <= '\u001F') or '\u007F';

    // A bare number is not a CSS length, and an invalid value takes down every inset that reads it - the
    // button stops being pinned at all and drifts off with the content. A number is also what an offset
    // bound to a numeric input arrives as, so it is read as pixels rather than dropped on the floor.
    private static string NormalizeFloatOffset(string floatOffset)
    {
        var offset = floatOffset.Trim();

        return double.TryParse(offset, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? $"{offset}px" : offset;
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        _buttonType = ButtonType ?? (EditContext is null ? BitButtonType.Button : BitButtonType.Submit);

        UpdateLoadingVisuals();

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (IsDisposed) return;

        // The autofocus attribute is written on the button, but a browser honors it only while the document is
        // still loading: an interactive render replaces the prerendered markup that took the focus, and a
        // WebAssembly page or a button rendered later never gets that far. So the first render gives the focus
        // itself, by the very rule the attribute is written by.
        if (firstRender && _autoFocus)
        {
            await RootElement.FocusSafelyAsync();
        }

        // Dragging only means anything for a button that is positioned, so the two parameters are read
        // together. The result is compared against what the script was last told, rather than re-sent on
        // every render: a button that is not draggable has nothing to tell the script.
        // The element is compared too: a button given an Href renders a link instead, which the script has never
        // seen, and it hands the move over to it - the one a button that is not draggable any more still keeps included.
        // A drag pins the button by an inline left/top of its own, which outranks every rule the anchor
        // classes bring. Setting the anchor again is the app asking for that position back, so what the
        // drag wrote is dropped - otherwise both parameters would silently do nothing after the first move.
        // So is a move made in another box: its left/top mean nothing in the container of a FloatAbsolute button once
        // it is pinned to the viewport, nor in the flow once it floats no more.
        // A button that is not draggable any more keeps its move, and so has one to drop; one that never was has not.
        bool? floatsInContainer = FloatAbsolute ? true : Float ? false : null;
        var resetsMove = _dotnetObj is not null && (_resetDragPosition || floatsInContainer != _floatsInContainer);

        _resetDragPosition = false;
        _floatsInContainer = floatsInContainer;

        var draggable = Draggable && floatsInContainer.HasValue;
        var toggled = draggable != _draggableEnabled;
        var replaced = _draggableElementId is not null && _draggableElementId != RootElement.Id;

        _draggableEnabled = draggable;

        // The calls go out in this order without waiting for one another, so that a button that stopped floating is not
        // left displaced for one more round trip. The script knows the button by its UniqueId and is handed the element,
        // since the Id is a parameter that may change while the button is being dragged.
        var toggle = Task.CompletedTask;

        if (toggled || replaced)
        {
            _draggableElementId = RootElement.Id;

            if (draggable)
            {
                _dotnetObj ??= DotNetObjectReference.Create(this);

                toggle = _js.BitDraggablesEnable(UniqueId, _dotnetObj, RootElement).AsTask();
            }
            else
            {
                toggle = _js.BitDraggablesDisable(UniqueId, keepsMove: true, RootElement).AsTask();
            }
        }

        var reset = resetsMove ? _js.BitDraggablesReset(UniqueId).AsTask() : Task.CompletedTask;

        await Task.WhenAll(toggle, reset);
    }



    // The position a drag left behind is only dropped once the button has rendered with the new anchor, so
    // the two never race: the class and the style land first, and the inline left/top go after them.
    internal void OnSetFloatAnchor()
    {
        _resetDragPosition = true;
    }

    // Only the Rel parameter itself is kept here, never the noopener a new tab adds to it: a null left for a link
    // that has no Rel is what lets GetRel fall back to a rel written by hand.
    internal void OnSetHrefRelAndTarget()
    {
        _rel = BitNewTabUtils.IsInPageHref(Href) || Rel.HasValue is false ? null : BitLinkRelUtils.GetRels(Rel.Value);
    }



    // Neither a target nor a rel written by hand is a parameter, so the rel the anchor renders is resolved against the
    // splatted one instead of overwriting it with the Rel parameter's null, and the reverse-tabnabbing guard is applied
    // once, here, against the target the anchor actually renders - unless the author already said what the opener
    // relationship should be.
    private string? GetRel(string? target)
    {
        var rel = _rel ?? GetSplattedAttribute("rel");

        if (BitNewTabUtils.IsInPageHref(Href)) return rel;

        return BitNewTabUtils.AddNoOpener(rel, target);
    }

    // An in-page href names the page it is on (see BitInPageHref), any other one is rendered as it is.
    private string? ResolveHref(string? href)
        => BitInPageHref.IsInPage(href) ? (_inPageHref ??= new(_serviceProvider, () => InvokeAsync(StateHasChanged))).Resolve(href!) : href;

    private string? GetTabIndex(bool ariaHidden)
    {
        // A control hidden from assistive technologies must not be reachable by Tab either, or a keyboard
        // user lands on something a screen reader has nothing to say about.
        if (ariaHidden) return "-1";

        // The hyphen-less TabIndex parameter is the one a page usually reaches for, but the attribute is also
        // splattable by its own name - and the attribute written here would otherwise overwrite that with null.
        var tabIndex = TabIndex ?? GetSplattedAttribute("tabindex");

        if (Disabled)
        {
            if (AllowDisabledFocus is false) return "-1";

            // anchors without an href are not focusable, so an explicit tabindex is required to keep them in the tab order
            return Href.HasValue() ? tabIndex ?? "0" : tabIndex;
        }

        // the href is removed while loading, so an explicit tabindex is required to keep the anchor focusable
        if (Loading && Href.HasValue()) return tabIndex ?? "0";

        // falls back to the browser default so the disabled state's tabindex does not stick around after re-enabling
        return tabIndex;
    }

    private string GetLabelPositionClass()
        => LoadingLabelPlacement switch
        {
            BitPlacement.Top => "bit-btn-top",
            BitPlacement.Start => "bit-btn-srt",
            BitPlacement.End => "bit-btn-end",
            BitPlacement.Bottom => "bit-btn-btm",
            _ => "bit-btn-end"
        };

    private async Task HandleOnClick(MouseEventArgs e)
    {
        if (Disabled) return;
        if (Loading && Reclickable is false) return;

        // The click that ends a drag is the drag's own, not a press of the button, so it is swallowed
        // before anything else happens - including the loading state, which would otherwise flash on
        // every drag of a Draggable floating button. The drag script swallows it before it gets here (see
        // _OnDragStart); this is for a caller still reporting a drag through the callbacks.
        if (_dragging)
        {
            _dragging = false;
            return;
        }

        var isLoading = Loading;

        // The loading state belongs to the latest click alone. A Reclickable button's re-click arrives while
        // that state is already on, so it only raises the event: entering it again would be a no-op, and
        // leaving it when this run ends would clear the spinner of the run that is still in flight - or,
        // for a handler that abandons its previous run by throwing into it, clear it on the way out of the
        // run the user has just replaced.
        var clickId = ++_clickId;

        if (AutoLoading && isLoading is false)
        {
            if (await AssignLoading(true) is false) return;

            UpdateLoadingVisuals();
        }

        try
        {
            await OnClick.InvokeAsync(isLoading);
        }
        finally
        {
            // in a finally so that a handler that throws leaves the button clickable again instead of
            // stranding it in a loading state that nothing will ever clear.
            if (AutoLoading && clickId == _clickId)
            {
                await AssignLoading(false);

                UpdateLoadingVisuals();
            }
        }
    }

    private void UpdateLoadingVisuals()
    {
        if (Loading)
        {
            if (_showLoading || _loadingDelayCts is not null) return;

            if (LoadingDelay < 1)
            {
                SetShowLoading(true);
                return;
            }

            _loadingDelayCts = new();
            _ = ShowLoadingAfterDelay(_loadingDelayCts.Token);
        }
        else
        {
            SetShowLoading(false);
            CancelLoadingDelay();
        }
    }

    private async Task ShowLoadingAfterDelay(CancellationToken token)
    {
        try
        {
            await Task.Delay(LoadingDelay, token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (IsDisposed || Loading is false || token.IsCancellationRequested) return;

        SetShowLoading(true);

        await InvokeAsync(StateHasChanged);
    }

    // The loading state changes the layout of the root element (the spinner is stacked over the content that
    // holds the size), so the class list has to be rebuilt whenever it flips - including the flip that comes
    // from the delay timer rather than from a parameter, which no [ResetClassBuilder] can see.
    private void SetShowLoading(bool value)
    {
        if (_showLoading == value) return;

        _showLoading = value;

        ClassBuilder.Reset();
    }

    private void CancelLoadingDelay()
    {
        if (_loadingDelayCts is null) return;

        _loadingDelayCts.Cancel();
        _loadingDelayCts.Dispose();
        _loadingDelayCts = null;
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        CancelLoadingDelay();

        _inPageHref?.Dispose();

        await base.DisposeAsync(disposing);

        if (_dotnetObj is not null)
        {
            // A drag still calls back through the reference until the script lets go of the button.
            await _dotnetObj.DisposeAfterAsync(() => _js.BitDraggablesDisable(UniqueId));
        }
    }



    // Draggables.ts is handed the element itself. The id stays rendered while the button is draggable, and on the render
    // that turns that off, for the pages that find such a button by it.
    internal override bool _NeedsRootId => Draggable || _draggableEnabled;
}
