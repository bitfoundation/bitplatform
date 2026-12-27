namespace Bit.BlazorUI;

public partial class BitBreadcrumbOption : ComponentBase, IDisposable
{
    internal const string _OPTION_ID_ATTRIBUTE = "data-bit-brc-opt";

    internal string _OptionId { get; } = BitShortId.NewId();

    private bool _disposed;
    private int _lastRenderPass;
    private int _lastParametersPass;
    private string? _lastParametersSignature;
    private RenderFragment<BitBreadcrumbOption>? _lastTemplate;
    private RenderFragment<BitBreadcrumbOption>? _lastOverflowTemplate;



    [CascadingParameter] protected BitBreadcrumb<BitBreadcrumbOption> Parent { get; set; } = default!;



    /// <summary>
    /// The accessible label of the breadcrumb option, replacing its text content for assistive technologies.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>
    /// CSS class attribute for breadcrumb option.
    /// </summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>
    /// URL to navigate to when the breadcrumb option is clicked.
    /// If provided, the breadcrumb option will be rendered as a link.
    /// </summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>
    /// Icon to render next to the item text.
    /// </summary>
    [Parameter] public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// Name of an icon to render next to the item text.
    /// </summary>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// Where the icon is rendered relative to the text, in place of the IconPlacement of the breadcrumb.
    /// </summary>
    [Parameter] public BitPlacement? IconPlacement { get; set; }

    /// <summary>
    /// Whether an option is disabled or not.
    /// </summary>
    [Parameter] public bool IsDisabled { get; set; }

    /// <summary>
    /// Display the breadcrumb option as the selected option.
    /// </summary>
    [Parameter] public bool IsSelected { get; set; }

    /// <summary>
    /// A unique value to use as a key of the breadcrumb option.
    /// </summary>
    [Parameter] public string? Key { get; set; }

    /// <summary>
    /// Click event handler of the breadcrumb option.
    /// </summary>
    [Parameter] public EventCallback<BitBreadcrumbOption> OnClick { get; set; }

    /// <summary>
    /// The custom template for the option in overflow list.
    /// </summary>
    [Parameter] public RenderFragment<BitBreadcrumbOption>? OverflowTemplate { get; set; }

    /// <summary>
    /// The relationship of the link of the breadcrumb option to the current document, rendered as the rel attribute of its anchor.
    /// </summary>
    /// <remarks>
    /// A link opening a new tab (<see cref="Target"/> of <c>_blank</c>) gets <c>noopener</c> added to whatever this
    /// says, unless it already says what the opener relationship should be (<see cref="BitLinkRels.NoOpener"/>,
    /// <see cref="BitLinkRels.NoReferrer"/> or <see cref="BitLinkRels.Opener"/>). Nothing adds <c>noreferrer</c> on its
    /// own: ask for it here where the page the link leads to must not learn which page it was followed from.
    /// </remarks>
    [Parameter] public BitLinkRels? Rel { get; set; }

    /// <summary>
    /// Style attribute for breadcrumb option.
    /// </summary>
    [Parameter] public string? Style { get; set; }

    /// <summary>
    /// The target of the link of the breadcrumb option (for example "_blank"), applied when the Href is provided.
    /// </summary>
    [Parameter] public string? Target { get; set; }

    /// <summary>
    /// The custom template for the option.
    /// </summary>
    [Parameter] public RenderFragment<BitBreadcrumbOption>? Template { get; set; }

    /// <summary>
    /// Text to display in the breadcrumb option.
    /// </summary>
    [Parameter] public string? Text { get; set; }

    /// <summary>
    /// The title (tooltip) of the breadcrumb option, useful to reveal the full text of a truncated option.
    /// </summary>
    [Parameter] public string? Title { get; set; }



    protected override void OnInitialized()
    {
        Parent?.RegisterOptions(this);

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        // The parent renders the visible items from the options and reads their data during its own
        // render, so a change to an option's parameters isn't reflected until the parent re-renders.
        // Notify it only when a rendered parameter actually changes; the guard avoids a render loop
        // since OnParametersSet runs on every parent render. Reference-type params are folded into a
        // value-based signature (e.g. the icon's CSS classes) so an equal-but-new instance won't churn.
        var signature = string.Join('\u001F', Text, Href, IconName, Icon?.GetCssClasses(), IsDisabled, IsSelected,
                                                  Class, Style, IconPlacement, Key, Title, Target, Rel, AriaLabel);

        // The parent renders the templates too, but one reading a variable of the page's markup (the one of a loop) is
        // another delegate on every render, the ones it asked for here included, so a change of theirs alone would ask
        // for the next render without an end. It counts once per pass of the parent's own parameters, and when the
        // parent has not rendered in between, which is a component around the option rendering on its own.
        var templatesChanged = (_lastTemplate != Template || _lastOverflowTemplate != OverflowTemplate)
                            && (_lastParametersPass != Parent?._ParametersPass || _lastRenderPass == Parent._RenderPass);

        var changed = _lastParametersSignature != signature || templatesChanged;

        if (_lastParametersSignature is not null && changed)
        {
            Parent?.NotifyOptionParametersChanged();
        }

        _lastParametersSignature = signature;
        _lastRenderPass = Parent?._RenderPass ?? 0;
        _lastParametersPass = Parent?._ParametersPass ?? 0;
        _lastTemplate = Template;
        _lastOverflowTemplate = OverflowTemplate;

        base.OnParametersSet();
    }

    // Renders a hidden marker element in place, whose DOM order (in the hidden options container of
    // the breadcrumb) is used to keep the order of the registered items in sync with the markup order
    // of the options, even when an option is added or removed conditionally later on.
    // The option renders nothing but this single flat marker, so the breadcrumb's DOM read-back
    // (Utils.getChildrenAttributes) sees exactly one marker per option, in markup order.
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, _OPTION_ID_ATTRIBUTE, _OptionId);
        builder.CloseElement();
    }



    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed || disposing is false) return;

        Parent?.UnregisterOptions(this);

        _disposed = true;
    }
}
