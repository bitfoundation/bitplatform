using Microsoft.AspNetCore.Components.Forms;

namespace Bit.BlazorUI;

/// <summary>
/// A lightweight and special type of button/link with icon-first styling, sized presets, and colorized text/icon support.
/// </summary>
public partial class BitActionButton : BitComponentBase
{
    private int _clickId;
    private string? _rel;
    private bool _autoFocus;
    private bool _showLoading;
    private BitButtonType _buttonType;
    private BitInPageHref? _inPageHref;
    private CancellationTokenSource? _loadingDelayCts;



    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// The EditContext, which is set if the button is inside an <see cref="EditForm"/>.
    /// The value is coming from the cascading value provided by the EditForm.
    /// </summary>
    [CascadingParameter] public EditContext? EditContext { get; set; }

    /// <summary>
    /// Gets or sets the cascading parameters for the action button component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple action button components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitActionButtonParams.ParamName)]
    public BitActionButtonParams? CascadingParameters { get; set; }



    /// <summary>
    /// Keeps the disabled action button focusable and discoverable by assistive technologies.
    /// When enabled, the disabled state is conveyed using the <c>aria-disabled</c> attribute instead of the
    /// native <c>disabled</c> attribute, so the button remains in the tab order while its action is suppressed.
    /// </summary>
    [Parameter] public bool AllowDisabledFocus { get; set; }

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
    /// If true, the action button automatically receives focus when the page renders (rendered as the <c>autofocus</c> attribute).
    /// </summary>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// If true, enters the loading state automatically while awaiting the OnClick event and prevents subsequent clicks by default.
    /// </summary>
    [Parameter] public bool AutoLoading { get; set; }

    /// <summary>
    /// Alias for <see cref="ChildContent"/>, the custom body of the action button (text and/or any render fragment).
    /// </summary>
    [Parameter] public RenderFragment? Body { get; set; }

    /// <summary>
    /// The type of the button element; defaults to <c>submit</c> inside an <see cref="EditForm"/> otherwise <c>button</c>.
    /// </summary>
    [Parameter] public BitButtonType? ButtonType { get; set; }

    /// <summary>
    /// The custom body of the action button (text and/or any render fragment).
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for the root, icon, and content sections of the action button.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitActionButtonClassStyles? Classes { get; set; }

    /// <summary>
    /// The color role of the action button. At rest it paints the icon and the spinner while the text keeps the neutral
    /// foreground; on hover and press it takes over the text as well, and it also picks the focus ring color.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-ActionButton-*</c> color variables it paints (icon, hover, active, focus
    /// and the disabled icon color); left unset, the action button is primary unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The value of the download attribute of the link rendered by the button when the Href parameter is provided.
    /// Instructs the browser to download the linked resource instead of navigating to it, using the provided value
    /// (if any) as the suggested file name (only works for same-origin, blob: and data: URLs).
    /// </summary>
    [Parameter] public string? Download { get; set; }

    /// <summary>
    /// The id of the form element that the action button is associated with (rendered as the <c>form</c> attribute).
    /// Allows a submit/reset button to be placed outside of its form element.
    /// </summary>
    [Parameter] public string? FormId { get; set; }

    /// <summary>
    /// Stretches the action button across the full available width. The icon and the content stay next to each other
    /// with <see cref="BitPlacement.Start"/>; <see cref="BitPlacement.End"/> reverses the inner wrapper, so the
    /// growing content pushes them to the opposite edges.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The value of the href attribute of the link rendered by the button.
    /// If provided, the component will be rendered as an anchor tag instead of button.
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
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.AddFriend</c>).
    /// <br />
    /// Browse available names in <c>BitIconName</c> of the <c>Bit.BlazorUI.Icons</c> nuget package or the gallery:
    /// <see href="https://blazorui.bitplatform.dev/iconography"/>.
    /// <br />
    /// The value is case-sensitive and must match a valid icon identifier.
    /// If not set or set to <c>null</c>, no icon will be rendered.
    /// <br />
    /// For external icon libraries, use <see cref="Icon"/> instead.
    /// </remarks>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether only the icon is displayed, without accompanying text.
    /// </summary>
    /// <remarks>
    /// Set this property to <see langword="true"/> to render the component with only its icon visible.
    /// When <see langword="false"/>, both icon and text are shown if available.
    /// <br />
    /// The button then takes the square shape of an icon button, so give it an <see cref="BitComponentBase.AriaLabel"/>:
    /// with the content dropped it has no text left to name it with.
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
    /// The custom template to render in place of the icon of the action button, which takes precedence over
    /// <see cref="Icon"/>, <see cref="IconName"/> and <see cref="IconUrl"/>.
    /// </summary>
    /// <remarks>
    /// Use it for an icon an icon font cannot carry, an inline SVG most of the time. It renders in the icon's own slot,
    /// so it keeps the icon's place, color, <see cref="IconPlacement"/> and <see cref="IconOnly"/> shape, gets the
    /// <c>Icon</c> class/style of <see cref="Classes"/> and <see cref="Styles"/>, and is hidden from assistive
    /// technologies just as the icon is while the button has a name of its own (content that renders something, an
    /// <see cref="BitComponentBase.AriaLabel"/>, an aria-label or an aria-labelledby). With none of them the template is
    /// left exposed, so an SVG with <c>role="img"</c> and an <c>aria-label</c> (or a <c>&lt;title&gt;</c>) names the
    /// button. Its font size is the icon size, so an SVG sized <c>1em</c> (or with no size of its own) is drawn as big as
    /// the icon it replaces, and <c>currentColor</c> follows the icon's color through every state. The spinner takes its
    /// slot while the button is loading, as it does the icon's; a template that names the button is then kept as
    /// screen-reader-only text, so the button does not lose its name while it works.
    /// </remarks>
    [Parameter] public RenderFragment? IconTemplate { get; set; }

    /// <summary>
    /// The url of a custom image to render as the icon of the action button, used when neither <see cref="Icon"/> nor <see cref="IconName"/> is set.
    /// </summary>
    [Parameter] public string? IconUrl { get; set; }

    /// <summary>
    /// Determines whether the action button is in loading mode or not.
    /// </summary>
    [Parameter, ResetClassBuilder, TwoWayBound]
    public bool Loading { get; set; }

    /// <summary>
    /// The delay in milliseconds before the loading indicator appears after entering the loading state.
    /// Useful to avoid a spinner flash for fast operations. The click-guard of the loading state applies immediately regardless of this delay.
    /// </summary>
    [Parameter] public int LoadingDelay { get; set; }

    /// <summary>
    /// The text to show next to the spinner while the action button is in the loading state, replacing the button body.
    /// It is also announced by screen readers through a status live region when the loading state starts.
    /// </summary>
    [Parameter] public string? LoadingLabel { get; set; }

    /// <summary>
    /// The custom template used to replace the default loading indicator inside the action button in the loading state.
    /// </summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// Keeps the content of the action button on a single line and ends it with an ellipsis where it does not fit.
    /// </summary>
    /// <remarks>
    /// The content wraps onto as many lines as it needs by default, which is what keeps a long label readable.
    /// Turn this on where the layout has a width of its own to protect - a stretched row in a settings list, a
    /// toolbar, a cell of a grid - and pair it with a <see cref="Title"/> so the part that was cut off is still
    /// reachable. It has no effect on a button left to hug its content, which is never narrower than its text.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool NoWrap { get; set; }

    /// <summary>
    /// Gets or sets the callback that is invoked when the component is clicked.
    /// </summary>
    /// <remarks>
    /// The callback receives a <see cref="MouseEventArgs"/> instance containing details about the mouse event.
    /// Assign this property to handle click interactions, such as responding to user input or triggering actions.
    /// </remarks>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>
    /// Enables re-clicking the action button while it is in the loading state.
    /// By default, clicks are ignored while the button is loading to protect against double submissions.
    /// </summary>
    /// <remarks>
    /// The re-click only raises <see cref="OnClick"/>: with <see cref="AutoLoading"/>, the state stays as it is until
    /// the run the last click started has ended.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Reclickable { get; set; }

    /// <summary>
    /// Gets or sets the relationship type between the current element and the linked resource, as defined by the link's rel attribute.
    /// </summary>
    /// <remarks>
    /// Sets the <c>rel</c> attribute for link-rendered buttons when <see cref="Href"/> is a non-anchor URL; ignored for empty or hash-only hrefs.
    /// The <c>rel</c> attribute specifies the relationship between the current document and the linked document.
    /// <br />
    /// Set this property to specify how the linked resource is related to the current context.
    /// Common values include "stylesheet", "noopener", or "nofollow". The value determines how browsers and search
    /// engines interpret the link.
    /// <br />
    /// When <see cref="Target"/> is set to <c>_blank</c> and no opener-related rel is provided, <c>noopener</c> is added automatically.
    /// </remarks>
    [Parameter]
    [CallOnSet(nameof(OnSetHrefRelAndTarget))]
    public BitLinkRels? Rel { get; set; }

    /// <summary>
    /// Sets the preset size (Small, Medium, Large) for typography and padding of the action button.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-ActionButton-*</c> size variables (min-height, padding, font size, icon
    /// size); left unset, the action button is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// If true, stops the propagation of the click event to the parent elements.
    /// Useful when the action button is placed inside clickable containers like rows or cards.
    /// </summary>
    [Parameter] public bool StopPropagation { get; set; }

    /// <summary>
    /// Gets or sets the custom CSS inline styles to apply to the action button component.
    /// </summary>
    /// <remarks>
    /// Use this property to override the default styles of the action button.
    /// If not set, the component uses its built-in styling.
    /// This property is typically used to provide additional visual customization.
    /// </remarks>
    [Parameter, ResetStyleBuilder] public BitActionButtonClassStyles? Styles { get; set; }

    /// <summary>
    /// Gets or sets the name of the target frame or window for the navigation action when the action button renders as an anchor (by providing the Href parameter).
    /// </summary>
    /// <remarks>
    /// Specify a value to control where the linked content will be displayed. Common values include
    /// "_blank" to open in a new window or tab, "_self" for the same frame, "_parent" for the parent frame, and "_top"
    /// for the full body of the window. If not set, the default browser behavior is used.
    /// <br />
    /// When set to <c>_blank</c> and no opener-related <see cref="Rel"/> is provided, <c>noopener</c> is added to the rel attribute automatically.
    /// </remarks>
    [Parameter]
    [CallOnSet(nameof(OnSetHrefRelAndTarget))]
    public string? Target { get; set; }

    /// <summary>
    /// The tooltip to show when the mouse is placed on the button.
    /// </summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// Underlines the text of the action button, which thickens on hover, for the link-style use inside running text.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Underlined { get; set; }



    /// <summary>
    /// Gives focus to the root element of the action button.
    /// </summary>
    public ValueTask FocusAsync() => RootElement.FocusAsync();



    protected override string RootElementClass => "bit-acb";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // Color and Size publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-ActionButton-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Color(Color, "bit-acb"));

        parts.Add(FullWidth, "bit-acb-fwi");

        parts.Add(IconOnly, "bit-acb-ion");

        parts.Add(Loading, "bit-acb-lod");

        // The pointer is taken away from a loading button only while it refuses the click: a Reclickable one is
        // still there to be clicked, and a rule keyed on the loading state alone would block the very re-click
        // Reclickable exists for.
        parts.Add(Loading && Reclickable is false, "bit-acb-lnc");

        parts.Add(NoWrap, "bit-acb-nwr");

        parts.Add(BitCssClasses.Size(Size, "bit-acb"));

        parts.Add(Underlined, "bit-acb-und");

        parts.Add(IconPlacement is BitPlacement.End, "bit-acb-eni");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        _buttonType = ButtonType ?? (EditContext is null ? BitButtonType.Button : BitButtonType.Submit);

        UpdateLoadingVisuals();

        base.OnParametersSet();
    }



    protected virtual async Task HandleOnClick(MouseEventArgs e)
    {
        if (Disabled) return;
        if (Loading && Reclickable is false) return;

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
            await OnClick.InvokeAsync(e);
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

        if (Disabled)
        {
            if (AllowDisabledFocus is false) return "-1";

            // The disabled anchor has no href, and an anchor without one is only focusable with an explicit tabindex.
            return Href.HasValue() ? TabIndex ?? "0" : TabIndex;
        }

        // The href is dropped while loading, so the anchor needs an explicit tabindex to keep the focus a keyboard
        // user gave it - otherwise it jumps to the document the moment the click starts the loading state.
        if (Loading && Href.HasValue()) return TabIndex ?? "0";

        return TabIndex;
    }

    private void UpdateLoadingVisuals()
    {
        if (Loading)
        {
            if (_showLoading || _loadingDelayCts is not null) return;

            if (LoadingDelay < 1)
            {
                _showLoading = true;
                return;
            }

            _loadingDelayCts = new();
            _ = ShowLoadingAfterDelay(_loadingDelayCts.Token);
        }
        else
        {
            _showLoading = false;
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

        _showLoading = true;

        await InvokeAsync(StateHasChanged);
    }

    private void CancelLoadingDelay()
    {
        if (_loadingDelayCts is null) return;

        _loadingDelayCts.Cancel();
        _loadingDelayCts.Dispose();
        _loadingDelayCts = null;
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
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        CancelLoadingDelay();

        _inPageHref?.Dispose();

        await base.DisposeAsync(disposing);
    }
}
