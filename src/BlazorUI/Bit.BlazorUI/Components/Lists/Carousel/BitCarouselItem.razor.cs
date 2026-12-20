using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// A single slide of a <see cref="BitCarousel"/>.
/// </summary>
/// <remarks>
/// The item is laid out and moved by the carousel that holds it, so its size, its position and its
/// transition are all assigned from there. Everything that describes the slide itself (its content,
/// its classes and styles, and the label assistive technologies read for it) belongs here.
/// </remarks>
public partial class BitCarouselItem : BitComponentBase
{
    [CascadingParameter] protected BitCarousel? Carousel { get; set; }



    /// <summary>
    /// The content of the carousel item (slide).
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }



    /// <summary>
    /// The zero based position of this item among the items of its carousel.
    /// </summary>
    /// <remarks>
    /// It is assigned by the carousel when the item registers itself, and kept up to date when
    /// items are added to or removed from the carousel at runtime.
    /// </remarks>
    public int Index
    {
        get => index;
        internal set
        {
            if (index == value) return;

            index = value;
            ClassBuilder.Reset();
            _renderPending = true;
        }
    }
    private int index;

    // Set by every change the carousel makes to this item (its index, its layout, its current state), and cleared
    // by the carousel's next render, which renders the item along with it (RenderPendingState). An item whose
    // parameters Blazor sees as unchanged (one without a ChildContent, for one) is not rendered again by a render
    // of the carousel on its own, so without it such a change would never reach the page.
    private bool _renderPending;



    private string internalStyle = string.Empty;
    internal string InternalStyle
    {
        get => internalStyle;
        set
        {
            if (internalStyle == value) return;

            internalStyle = value;
            StyleBuilder.Reset();
            _renderPending = true;
        }
    }

    private string internalTransformStyle = string.Empty;
    internal string InternalTransformStyle
    {
        get => internalTransformStyle;
        set
        {
            if (internalTransformStyle == value) return;

            internalTransformStyle = value;
            StyleBuilder.Reset();
            _renderPending = true;
        }
    }

    private string internalTransitionStyle = string.Empty;
    internal string InternalTransitionStyle
    {
        get => internalTransitionStyle;
        set
        {
            if (internalTransitionStyle == value) return;

            internalTransitionStyle = value;
            StyleBuilder.Reset();
            _renderPending = true;
        }
    }

    // The fade effect cross-fades the slides in place instead of translating them, so the opacity
    // (and the stacking order that keeps the incoming slide on top) is held apart from the transform.
    private string internalFadeStyle = string.Empty;
    internal string InternalFadeStyle
    {
        get => internalFadeStyle;
        set
        {
            if (internalFadeStyle == value) return;

            internalFadeStyle = value;
            StyleBuilder.Reset();
            _renderPending = true;
        }
    }

    // Whether the slide is one of the ones currently on screen. It drives the inert/aria-hidden
    // state, so the slides that are scrolled out of the view are not reachable with the keyboard
    // and are not read out by screen readers, and it is also what the current item class and style
    // of the carousel hang on. A change is rendered with the carousel's next render (RenderPendingState),
    // never on its own: see BitCarousel.RenderItemsCurrentState. It starts out true so the slides rendered
    // before the first layout are not inert; a slide added after it is given its state as it registers
    // (BitCarousel.RegisterItem).
    private bool internalIsCurrent = true;
    internal bool InternalIsCurrent
    {
        get => internalIsCurrent;
        set
        {
            if (internalIsCurrent == value) return;

            internalIsCurrent = value;
            ClassBuilder.Reset();
            StyleBuilder.Reset();
            _renderPending = true;
        }
    }

    internal void RenderPendingState()
    {
        if (_renderPending is false) return;

        _renderPending = false;

        StateHasChanged();
    }

    // The accessible name a slide falls back to counts the slides around it, so the carousel asks its
    // items to render again when it gains or loses one of them. It is asked in the same re-layout that
    // moves the current slides, so it is rendered with the carousel's next render too: a slide rendered
    // on its own there would hand the page its new current state ahead of the others'.
    internal void Refresh()
    {
        _renderPending = true;
    }

    // The item and current item parts of the carousel's Classes and Styles are part of this item's own strings.
    internal void RefreshClassStyles()
    {
        ClassBuilder.Reset();
        StyleBuilder.Reset();

        StateHasChanged();
    }

    protected override string RootElementClass => "bit-crsi";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Carousel?.Classes?.Item);

        // The stylesheet keeps the first slide on screen until the carousel has laid the slides out, so
        // a prerendered carousel is not a blank box. It is marked here rather than picked out with a
        // positional selector, which would fall over the moment anything else sits before the slides.
        parts.Add(Index == 0, "bit-crsi-fst");

        if (InternalIsCurrent)
        {
            parts.Add($"bit-crsi-cur {Carousel?.Classes?.CurrentItem}".Trim());
        }
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        // These are registered before the Style parameter of the base class, so an explicit style
        // assigned to a slide still wins over the layout the carousel computes for it.
        parts.Add(InternalStyle);
        parts.Add(InternalTransformStyle);
        parts.Add(InternalTransitionStyle);
        parts.Add(InternalFadeStyle);
        parts.Add(Carousel?.Styles?.Item);
        if (InternalIsCurrent)
        {
            parts.Add(Carousel?.Styles?.CurrentItem);
        }
    }

    protected override Task OnInitializedAsync()
    {
        Carousel?.RegisterItem(this);

        return base.OnInitializedAsync();
    }



    // The accessible name of a slide falls back to its position, which is what the carousel pattern
    // of the ARIA authoring practices asks for when a slide has nothing better to be called.
    private string? GetAriaLabel()
    {
        if (AriaLabel.HasValue()) return AriaLabel;

        var count = Carousel?.ItemsCount ?? 0;

        if (count < 1) return null;

        var format = Carousel?.ItemAriaLabelFormat;

        if (format.HasValue())
        {
            try
            {
                return string.Format(CultureInfo.CurrentCulture, format!, Index + 1, count);
            }
            catch (FormatException) { } // a format that cannot be filled in falls back to the default one
        }

        return string.Format(CultureInfo.CurrentCulture, "{0} of {1}", Index + 1, count);
    }



    protected override ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return base.DisposeAsync(disposing);

        Carousel?.UnregisterItem(this);

        return base.DisposeAsync(disposing);
    }



    // The carousel tells the item a focus came from by the id the browser reports for it.
    internal override bool _NeedsRootId => true;
}
