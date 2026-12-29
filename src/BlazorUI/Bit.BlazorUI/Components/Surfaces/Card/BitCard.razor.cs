
namespace Bit.BlazorUI;

/// <summary>
/// A Card provides a container to wrap around a specific content. Keeping a card to a single subject keeps the design clean.
/// </summary>
public partial class BitCard : BitComponentBase
{
    private string? _rel;
    private BitInPageHref? _inPageHref;
    private ElementReference _stretchedRef;

    // The tag the root is rendered as, resolved from Element whenever the parameters change rather than on every render.
    private string _element = "div";

    // Whether the button keys were registered on the root element the card has now. A new tag replaces the root with
    // another element, which has none of the listeners the last one was given, so it is cleared whenever the tag
    // changes - whether or not the root was a control at the time.
    private bool _buttonKeysRegistered;

    // Whether the card was sectioned, whether it was a control and whether that control was a button the last time
    // its classes were built. None of them is a parameter the generated setter can watch for: they are read off
    // templates and event callbacks, and a lambda or a template written in markup is a new delegate on every
    // render, so watching them there would rebuild the class string on every render of every card. They are
    // compared here instead.
    private (bool Sectioned, bool Interactive, bool Button)? _classState;

    // A card that leads somewhere gets a stretched anchor laid over it rather than becoming one: an anchor
    // that wraps the whole card would swallow every link and button inside it, which is neither valid HTML
    // nor reachable by a screen reader, and it would read the entire card out as the name of one link.
    private bool _IsLink => Href.HasValue();

    // Binding Selected turns the card into a toggle, the same way a click handler turns it into a button.
    private bool _IsToggle => SelectedChanged.HasDelegate;

    // Whether the card has a selected state to report at all. A bound Selected always has one, and so does a card
    // that was handed the state ready-made rather than letting the card flip it - a card drawing the selection ring
    // while saying nothing about it would be a control whose state only the sighted reader can see.
    private bool _IsSelectable => _IsToggle || Selected;

    private bool _IsClickable => OnClick.HasDelegate || _IsToggle;

    // A clickable card is a button only where there is no stretched link to be the control instead - two controls
    // over the same surface would be two tab stops on something the reader sees as a single thing.
    private bool _IsButton => _IsClickable && _IsLink is false;

    // The role the app splatted onto the root, read in one place so the markup and the checks below never disagree
    // about whether there is one. A blank role says nothing, and is treated as no role at all - which also puts the
    // role the card works out for itself in its place.
    private string? _SplattedRole => GetSplattedAttribute("role") is { } value && value.HasValue() ? value.Trim() : null;

    // Where that button lives. A card the app splatted a widget role onto - an option of a listbox, a tab of a tab
    // strip, a row of a grid - is that control itself, so the root takes the focus and the keys. Any other clickable
    // card lays a native button over its surface the way a linked card lays its anchor, rather than turning the root
    // into one: the children of a button are presentational, so the root as a button would bury the controls of its
    // Actions, Footer and FloatingActions inside another control and could never keep its title a heading. That
    // includes a card splatted with a structural role - a listitem, an article, a region, a group - which says what
    // the card is on the page rather than what it does, and has to keep the button to be a control at all.
    private bool _HasControlRole => _SplattedRole is "button" or "checkbox" or "columnheader" or "gridcell" or "link"
                                                  or "menuitem" or "menuitemcheckbox" or "menuitemradio" or "option"
                                                  or "radio" or "row" or "rowheader" or "switch" or "tab" or "treeitem";

    private bool _IsRootControl => _IsButton && _HasControlRole;

    private bool _IsStretchedButton => _IsButton && _HasControlRole is false;

    private bool _HasStretchedControl => _IsLink || _IsStretchedButton;

    // A card that carries any of the parts below is laid out as a stack of them, with the padding moved from
    // the root onto each part so that the cover can run edge to edge. A card that carries none of them keeps
    // the plain padded box it has always been.
    private bool _IsSectioned => _HasCover || _HasHeader || Footer is not null || Loading;

    private bool _HasCover => Cover is not null || ImageUrl.HasValue();

    private bool _HasMain => _HasHeader || Footer is not null || Loading || ChildContent is not null;

    private bool _HasHeader => HeaderTemplate is not null
                            || Title.HasValue()
                            || Subtitle.HasValue()
                            || Actions is not null
                            || IconTemplate is not null
                            || Icon is not null
                            || IconName.HasValue()
                            || IconUrl.HasValue();

    // A div is a generic element, which ARIA prohibits naming, so a name given to one is not guaranteed to be read
    // unless the card gives it a role as well. The same goes for every other tag whose role prohibits a name - a
    // paragraph, an emphasis, a header or footer inside a section - and for a tag with no role at all, so only the tags
    // below keep the role of their own that a name can be given to: a role the card picked would take that away.
    private bool _HasNameableRole => _NameableRoleElements.Contains(_element);

    private static readonly HashSet<string> _NameableRoleElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "address", "article", "aside", "blockquote", "fieldset", "figure", "form", "li", "main", "nav", "search", "section"
    };

    // Tags the card is never rendered as, falling back to the default instead: their content model cannot hold the
    // card's blocks and controls, or the browser does not show what they hold. An interactive one - an anchor, a button,
    // a label, a summary - would nest the controls of the card in another control, and a button root submits the form
    // around it; a paragraph, a heading or an anchor is closed by the HTML parser at the first block or anchor inside
    // it, which leaves the content of the card outside it; the list, table and select families only hold their own
    // items; and the rest render their content hidden, as text, as fallback or not at all.
    private static readonly HashSet<string> _UnsupportedElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "audio", "body", "button", "canvas", "caption", "col", "colgroup", "datalist", "details", "dialog", "dl",
        "frameset", "h1", "h2", "h3", "h4", "h5", "h6", "head", "hgroup", "html", "iframe", "label", "math", "menu",
        "noscript", "object", "ol", "optgroup", "option", "p", "picture", "script", "select", "style", "summary", "svg",
        "table", "tbody", "td", "template", "textarea", "tfoot", "th", "thead", "title", "tr", "ul", "video"
    };

    // The sectioning elements of HTML: what they hold is a section of the page, which the heading inside it titles.
    private bool _IsSectioningElement => _element.Equals("article", StringComparison.OrdinalIgnoreCase)
                                      || _element.Equals("aside", StringComparison.OrdinalIgnoreCase)
                                      || _element.Equals("nav", StringComparison.OrdinalIgnoreCase)
                                      || _element.Equals("section", StringComparison.OrdinalIgnoreCase);



    /// <summary>
    /// Gets or sets the cascading parameters for the card component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple card components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitCardParams.ParamName)]
    public BitCardParams? CascadingParameters { get; set; }



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// Draws an accent bar in one of the roles of the theme along the inline-start edge of the card.
    /// </summary>
    /// <remarks>
    /// The bar is laid over that edge rather than added to the border, so it moves nothing inside the card, covers the
    /// start side of an Outlined card's rule, follows its corner radius, runs over a cover and stays on the start side of
    /// a right-to-left card. Since it takes no room, it also covers the first few pixels of the content of a card with
    /// <see cref="NoPadding"/>. Setting it wins over the <c>--bit-Card-accent-color</c> variable, which draws the bar on
    /// its own; with neither of the two there is no bar.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Accent { get; set; }

    /// <summary>
    /// The content rendered at the trailing edge of the header of the card.
    /// </summary>
    /// <remarks>
    /// This is the slot for whatever acts on the card as a whole - an overflow menu, a dismiss button, a
    /// status tag. It sits beside the title rather than inside it, so it can hold real controls, and it is
    /// raised above the stretched link of a card that has an <see cref="Href"/> so those controls stay clickable.
    /// <br />
    /// Where the title and the actions do not fit side by side, the actions move to a line of their own under it, except
    /// under a <see cref="HeaderTemplate"/>, which lays itself out. A control whose width changes as it is used (a button
    /// with a longer label while it loads) can cross that limit and move under the pointer: give it the width of its
    /// longest label, or keep the header on one line with a <c>flex-wrap: nowrap</c> in the <c>Header</c> of
    /// <see cref="Styles"/>.
    /// </remarks>
    [Parameter] public RenderFragment? Actions { get; set; }

    /// <summary>
    /// The color kind of the background of the card.
    /// </summary>
    /// <remarks>
    /// Leaving it unset paints the card in the <c>--bit-Card-background</c> variable, or in the secondary background
    /// of the theme where that is not set either; setting it wins over the variable.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColorKind? Background { get; set; }

    /// <summary>
    /// The color kind of the border of the card.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitColorKind? Border { get; set; }

    /// <summary>
    /// The content of the card.
    /// </summary>
    /// <remarks>
    /// It renders on its own inside the padding of the card, unless the card also has a cover, a header or a
    /// footer - then it renders as the body between them.
    /// </remarks>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the card.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitCardClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the card.
    /// </summary>
    /// <remarks>
    /// Setting it paints the card in one of the roles of the theme instead of in the neutral surface colors,
    /// in the way the <see cref="Variant"/> asks for. Leaving it unset keeps the card a plain surface, which
    /// is what <see cref="Background"/> and <see cref="Border"/> then paint.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The full-bleed media at the head of the card, rendered outside the padding and clipped to the corner of the card.
    /// </summary>
    /// <remarks>
    /// It takes precedence over <see cref="ImageUrl"/>, so a card that needs more than a single picture there
    /// - a carousel, a chart, a video - can render whatever it likes into the same place.
    /// </remarks>
    [Parameter] public RenderFragment? Cover { get; set; }

    /// <summary>
    /// Lays the cover of the card behind its content instead of above it, filling the whole surface.
    /// </summary>
    /// <remarks>
    /// This is the hero card: a picture the size of the card with the header, the body and the footer written
    /// over it. The picture carries no scrim unless it is given one through the <c>--bit-Card-scrim</c> variable, so
    /// give the card one - and a foreground to go with it, through <c>--bit-Card-color</c> - and give it a
    /// <see cref="Height"/> or a <see cref="MinHeight"/> - an overlaid cover is taken out of the flow and no
    /// longer makes the card as tall as the picture. It wins over <see cref="Horizontal"/> and its breakpoints,
    /// which lay the same cover beside the content rather than behind it.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool CoverOverlay { get; set; }

    /// <summary>
    /// The aspect ratio the cover of the card is drawn at, as a CSS ratio such as <c>16 / 9</c>.
    /// </summary>
    /// <remarks>
    /// The cover is then sized by the ratio rather than by the picture inside it, and the picture fills it - which is
    /// what keeps a row of cards level whatever the pictures turn out to be, and keeps it level while the column
    /// narrows, which the fixed <see cref="ImageHeight"/> cannot do. It has nothing to size on a cover laid behind the
    /// content by <see cref="CoverOverlay"/>, which is as tall as the card is.
    /// </remarks>
    [Parameter, ResetClassBuilder, ResetStyleBuilder]
    public string? CoverRatio { get; set; }

    /// <summary>
    /// The width of the cover of a horizontal card.
    /// </summary>
    /// <remarks>
    /// It only means anything while the card is horizontal - through <see cref="Horizontal"/>, or at the widths
    /// <see cref="HorizontalXs"/> to <see cref="HorizontalXxl"/> make it so - since a cover above the content is as wide
    /// as the card is. The default is a third of the width of the card.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public string? CoverWidth { get; set; }

    /// <summary>
    /// Draws a hairline between the header and the body of the card and between its body and its footer.
    /// </summary>
    /// <remarks>
    /// It only means anything on a card that is laid out as a stack of parts, and a part on the outer edge of
    /// that stack - a header with nothing under it, a footer with nothing over it - draws no rule of its own.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Divider { get; set; }

    /// <summary>
    /// The download attribute of the stretched link of the card.
    /// </summary>
    /// <remarks>
    /// It only reaches the anchor a card lays over itself while <see cref="Href"/> is set.
    /// </remarks>
    [Parameter] public string? Download { get; set; }

    /// <summary>
    /// The custom html element used for the root node. The default is "div".
    /// </summary>
    /// <remarks>
    /// A card is very often a section of the page, and HTML has names for those: an "article" for a card that stands
    /// on its own - a post, a product, a comment - a "section" for one part of a page, an "aside" for content beside
    /// the main flow and a "nav" for a card of links. The name is what tells assistive technologies which of them the
    /// card is; the looks and every other parameter of the card work the same whichever tag is rendered.
    /// <br />
    /// A card rendered as one of those four is titled by its <see cref="Title"/>: the root gets an aria-labelledby
    /// pointing at the title, which is what makes a "section" a region a reader can find among the landmarks of the
    /// page. That is left out where the card is named some other way - an <see cref="BitComponentBase.AriaLabel"/>,
    /// an aria-label or aria-labelledby of the page's own, a role splatted onto the root, a custom
    /// <see cref="HeaderTemplate"/> that takes the title off - and on a card with a <see cref="Href"/> or an
    /// <see cref="OnClick"/>, whose name belongs to the link or the button stretched over it. A card rendered as a tag
    /// whose own role can be named - an "article", an "aside", a "nav", a "section", a "form", a "li", a "figure", a
    /// "blockquote", a "fieldset", an "address", a "main" or a "search" - is not given the group role a named card
    /// otherwise gets, since that role would take its own away; any other tag is, as a "div" is. A disabled card rendered
    /// as a "fieldset" also writes the native disabled attribute, with aria-disabled beside it, which disables every form
    /// control inside it.
    /// <br />
    /// The name is used as written, but only while it is a name a tag can have - a letter followed by letters, digits
    /// and the "-", "_", "." and ":" that join them - and one that can hold the content of a card. Anything else falls
    /// back to the default tag: a void element such as an "hr", an interactive one such as an "a", a "button" or a
    /// "label", one the HTML parser closes at the first block inside it such as a "p" or an "h1"-"h6", the list,
    /// table and select families, which hold only their own items, and those whose content is hidden or not
    /// rendered, such as a "template", a "details", a "dialog", a "textarea" or a "script".
    /// </remarks>
    [Parameter] public string? Element { get; set; }

    /// <summary>
    /// Sets the shadow elevation level of the card (0-24). Maps to theme shadow variables (--bit-shd-1 to --bit-shd-24).
    /// </summary>
    /// <remarks>
    /// 0 is a card with no shadow at all, which is the same thing <see cref="NoShadow"/> asks for; leaving it
    /// unset keeps the shadow the theme gives every card surface.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public int? Elevation { get; set; }

    /// <summary>
    /// The content floated over the leading corner of the card, above everything else on its surface.
    /// </summary>
    /// <remarks>
    /// This is the slot for the control a picture card keeps in its corner - a favourite toggle, a selection box, a
    /// dismiss button - which <see cref="Actions"/> cannot hold on such a card, since the header it renders into sits
    /// under the cover rather than over it. It is raised above the stretched link of a card that has an
    /// <see cref="Href"/>, so the control in it stays clickable, and it floats over the card whether the card is laid
    /// out as a stack of parts or is still a plain padded box.
    /// </remarks>
    [Parameter] public RenderFragment? FloatingActions { get; set; }

    /// <summary>
    /// The content rendered under the body of the card, outside its padding block.
    /// </summary>
    /// <remarks>
    /// This is the slot for the actions of the card - the buttons and links a reader is meant to act on. It is
    /// raised above the stretched link of a card that has an <see cref="Href"/>, so those controls stay
    /// clickable rather than being covered by it.
    /// </remarks>
    [Parameter] public RenderFragment? Footer { get; set; }

    /// <summary>
    /// Makes the card height 100% of its parent container.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullHeight { get; set; }

    /// <summary>
    /// Makes the card width and height 100% of its parent container.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullSize { get; set; }

    /// <summary>
    /// Makes the card width 100% of its parent container.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The custom template rendered as the header of the card, in place of the icon, the title and the subtitle.
    /// </summary>
    /// <remarks>
    /// <see cref="Actions"/> still renders beside it, so the trailing controls of the header survive a custom
    /// header. What does not survive is the <see cref="Title"/> and the <see cref="Subtitle"/> - a linked or
    /// clickable card with a header of its own therefore names its stretched link or button with its body, or with
    /// everything it says where it has no body, and wants a <see cref="BitComponentBase.AriaLabel"/> to say it
    /// shorter.
    /// </remarks>
    [Parameter] public RenderFragment? HeaderTemplate { get; set; }

    /// <summary>
    /// The heading level the title of the card reports itself as (1-6).
    /// </summary>
    /// <remarks>
    /// A card in a list of cards is usually a section of the page, and the title of such a section is a
    /// heading - which is what lets a screen reader user jump between the cards instead of reading through
    /// them. Leaving it unset keeps the title plain text, which is the right choice for a card whose title is
    /// only a label. Values outside 1-6 are ignored, and so is any value at all on a card splatted with a role
    /// that presents its children, such as an <c>option</c> or a <c>tab</c>: what such a role holds is read as the
    /// name of the control rather than as structure, so a heading in one is never reached and is left off the card
    /// entirely. A card made clickable through <see cref="OnClick"/> keeps it, since its button is stretched over
    /// the content rather than wrapped around it.
    /// </remarks>
    [Parameter] public int? HeadingLevel { get; set; }

    /// <summary>
    /// Sets the height of the card explicitly.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? Height { get; set; }

    /// <summary>
    /// Lays the cover of the card beside its content instead of above it.
    /// </summary>
    /// <remarks>
    /// It only changes anything on a card that has a cover, a header or a footer - a card that is only a
    /// padded box has nothing to lay out.
    /// <br />
    /// This is the orientation of the card at every width. <see cref="HorizontalXs"/> to <see cref="HorizontalXxl"/>
    /// replace it from their own breakpoint upwards, which is what puts the picture above the words on a phone and
    /// beside them on a desktop. A params object supplies none of those breakpoints to a card that set this itself.
    /// <br />
    /// A card horizontal at every width carries the <c>bit-crd-hrz</c> class. A card whose orientation changes with the
    /// width carries one <c>bit-crd-hrz-xs</c> to <c>bit-crd-hrz-xxl</c> class per breakpoint band it is horizontal in
    /// instead, and no <c>bit-crd-hrz</c>. A band class names where the card is horizontal, not that it is horizontal at
    /// the current width, so a rule of the app's own written against <c>bit-crd-hrz</c> reaches the first kind only, and
    /// one meant for a responsive card is written against the band's class inside that band's media query.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Horizontal { get; set; }

    /// <summary>
    /// Gets or sets the orientation of the card from the large breakpoint (from 1280px) upwards.
    /// </summary>
    /// <remarks>
    /// True lays the cover beside the content and false above it, and the value keeps applying to every wider breakpoint until another one replaces it.
    /// </remarks>
    [Parameter, ResetClassBuilder, Outranks(nameof(Horizontal))]
    public bool? HorizontalLg { get; set; }

    /// <summary>
    /// Gets or sets the orientation of the card from the medium breakpoint (from 960px) upwards.
    /// </summary>
    /// <remarks>
    /// True lays the cover beside the content and false above it, and the value keeps applying to every wider breakpoint until another one replaces it.
    /// </remarks>
    [Parameter, ResetClassBuilder, Outranks(nameof(Horizontal))]
    public bool? HorizontalMd { get; set; }

    /// <summary>
    /// Gets or sets the orientation of the card from the small breakpoint (from 600px) upwards.
    /// </summary>
    /// <remarks>
    /// True lays the cover beside the content and false above it, and the value keeps applying to every wider breakpoint until another one replaces it.
    /// </remarks>
    [Parameter, ResetClassBuilder, Outranks(nameof(Horizontal))]
    public bool? HorizontalSm { get; set; }

    /// <summary>
    /// Gets or sets the orientation of the card from the extra large breakpoint (from 1920px) upwards.
    /// </summary>
    /// <remarks>
    /// True lays the cover beside the content and false above it, and the value keeps applying to every wider breakpoint until another one replaces it.
    /// </remarks>
    [Parameter, ResetClassBuilder, Outranks(nameof(Horizontal))]
    public bool? HorizontalXl { get; set; }

    /// <summary>
    /// Gets or sets the orientation of the card from the extra small breakpoint (from 0px) upwards.
    /// </summary>
    /// <remarks>
    /// True lays the cover beside the content and false above it, and the value keeps applying to every wider breakpoint
    /// until another one replaces it - so a card whose picture sits above its words on a phone and beside them from a
    /// tablet up is written as <see cref="HorizontalSm"/> alone, the same way a <see cref="BitStack"/> turns from a column
    /// into a row.
    /// <br />
    /// <see cref="Horizontal"/> is the base of that chain and is what applies at any breakpoint none of these reach.
    /// Everything a horizontal card does follows the orientation each breakpoint gives - the cover taking
    /// <see cref="CoverWidth"/> of the card, the picture filling the height of the row, <see cref="Reversed"/> putting
    /// the cover on the trailing edge rather than under the body - and <see cref="CoverOverlay"/> still wins over it at
    /// every width.
    /// </remarks>
    [Parameter, ResetClassBuilder, Outranks(nameof(Horizontal))]
    public bool? HorizontalXs { get; set; }

    /// <summary>
    /// Gets or sets the orientation of the card from the extra extra large breakpoint (from 2560px) upwards.
    /// </summary>
    /// <remarks>
    /// True lays the cover beside the content and false above it.
    /// </remarks>
    [Parameter, ResetClassBuilder, Outranks(nameof(Horizontal))]
    public bool? HorizontalXxl { get; set; }

    /// <summary>
    /// Raises the card to its hover shadow while the pointer is over it, and gives it the hover border color
    /// and the hover lift that the --bit-Card-hover-border-color and --bit-Card-hover-lift variables set.
    /// </summary>
    /// <remarks>
    /// A clickable card or a linked one does so on its own (and shades its surface as well); this is for a card
    /// that reacts to the pointer without being a control itself. Nothing moves unless --bit-Card-hover-lift
    /// is set.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Hoverable { get; set; }

    /// <summary>
    /// The URL the whole card leads to, rendered as an anchor stretched over the surface of the card.
    /// </summary>
    /// <remarks>
    /// Everything in <see cref="Actions"/> and <see cref="Footer"/> stays above that anchor and keeps working;
    /// an interactive element anywhere else in the card is covered by it, so put the controls of a linked card
    /// in one of those two slots, and so is the text of the body, which a reader can no longer select with the
    /// pointer, nor scroll with the wheel on a card with <see cref="ScrollableBody"/> - the price the block-link
    /// pattern pays everywhere it is used. The anchor is named by <see cref="BitComponentBase.AriaLabel"/>, by an
    /// <c>aria-labelledby</c> splatted onto the card, by its <see cref="Title"/>, by its <see cref="Subtitle"/> or by
    /// its body, in that order, and failing all of those by everything the card says; the name is moved onto the
    /// anchor rather than left on the card as a second copy of itself.
    /// </remarks>
    [Parameter, CallOnSet(nameof(OnSetHrefAndRel)), ResetClassBuilder]
    public string? Href { get; set; }

    /// <summary>
    /// The leading icon of the header of the card.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// The name of the leading icon of the header of the card.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? IconName { get; set; }

    /// <summary>
    /// The custom template rendered in the leading slot of the header of the card, in place of the icon.
    /// </summary>
    /// <remarks>
    /// This is the slot for an avatar, a logo or a thumbnail that leads the header. Unlike
    /// <see cref="HeaderTemplate"/> it keeps the <see cref="Title"/> and the <see cref="Subtitle"/> beside it -
    /// and with them the name a linked card gives its stretched anchor.
    /// </remarks>
    [Parameter] public RenderFragment? IconTemplate { get; set; }

    /// <summary>
    /// The url of a custom image rendered as the leading icon of the header of the card, used when neither
    /// <see cref="IconTemplate"/>, <see cref="Icon"/> nor <see cref="IconName"/> is set.
    /// </summary>
    /// <remarks>
    /// The picture is sized like the glyph is (<c>--bit-Card-icon-size</c>) and drawn as decoration hidden from
    /// assistive technologies, beside the title that names the card.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? IconUrl { get; set; }

    /// <summary>
    /// The alternate text of the cover image of the card.
    /// </summary>
    /// <remarks>
    /// A cover image is decorative next to the title beside it, so with no alt of its own it renders an empty
    /// one and is skipped by assistive technologies. Give it a value only where the picture says something the
    /// rest of the card does not.
    /// </remarks>
    [Parameter] public string? ImageAlt { get; set; }

    /// <summary>
    /// The height of the cover image of the card.
    /// </summary>
    /// <remarks>
    /// The image is cropped to fill it rather than stretched, so a row of cards keeps the same picture height
    /// whatever the aspect ratios of the pictures are.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public string? ImageHeight { get; set; }

    /// <summary>
    /// The loading behavior of the cover image of the card, eager or lazy.
    /// </summary>
    /// <remarks>
    /// A page of cards is the case lazy loading exists for: it holds the request for every picture that is not
    /// near the viewport yet. Leave it unset - or set it to eager - for the cards above the fold, whose pictures
    /// are what the reader is waiting for.
    /// </remarks>
    [Parameter] public BitImageLoading? ImageLoading { get; set; }

    /// <summary>
    /// The part of the cover image of the card that is kept in frame, as a CSS object-position such as <c>top</c> or <c>50% 20%</c>.
    /// </summary>
    /// <remarks>
    /// A cover given an <see cref="ImageHeight"/> or a <see cref="CoverRatio"/> is a crop of the picture rather
    /// than the whole of it, and the crop is taken from the middle unless this says otherwise - which is what a
    /// portrait whose face sits at the top of the frame, or a landscape whose horizon sits at the bottom, needs.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public string? ImagePosition { get; set; }

    /// <summary>
    /// The URL of the cover image at the head of the card.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? ImageUrl { get; set; }

    /// <summary>
    /// Stands the body of the card in with a placeholder while its content is being fetched.
    /// </summary>
    /// <remarks>
    /// The header keeps rendering - the title of a card is known before its content is - and the root reports
    /// itself as busy so a screen reader knows the card is not finished. Use <see cref="LoadingTemplate"/> for
    /// a placeholder of your own.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Loading { get; set; }

    /// <summary>
    /// The custom placeholder rendered in the body of the card while <see cref="Loading"/> is set.
    /// </summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// Sets the maximum height of the card.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? MaxHeight { get; set; }

    /// <summary>
    /// Sets the maximum width of the card.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? MaxWidth { get; set; }

    /// <summary>
    /// Sets the minimum height of the card.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? MinHeight { get; set; }

    /// <summary>
    /// Sets the minimum width of the card.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? MinWidth { get; set; }

    /// <summary>
    /// Removes the default padding of the card.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool NoPadding { get; set; }

    /// <summary>
    /// Removes the default shadow around the card.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool NoShadow { get; set; }

    /// <summary>
    /// The callback for when the card is clicked.
    /// </summary>
    /// <remarks>
    /// Setting it makes the card a button the way <see cref="Href"/> makes it a link: a native button is stretched
    /// over the surface, which takes the focus, answers Enter and Space, and is named by the <see cref="Title"/> and
    /// described by the <see cref="Subtitle"/> (or named by <see cref="BitComponentBase.AriaLabel"/>, or by the
    /// body, or failing all of those by everything the card says). The root stays a plain box, so its title can
    /// still be a heading and the controls in <see cref="Actions"/>, <see cref="Footer"/> and
    /// <see cref="FloatingActions"/> stay controls of their own; their clicks and key presses never fire this a
    /// second time, nor reach whatever holds the card. Unlike the anchor of a linked card, the button lets the
    /// pointer through: a click anywhere else on the card reaches the root and fires this, and the body still
    /// scrolls and its controls still answer the pointer - a click on one of them fires this as well, the same way
    /// Enter on one does, unless it stops the click itself. A card splatted with a widget <c>role</c> of its own - an
    /// <c>option</c>, a <c>tab</c>, a <c>row</c> - is that control itself instead: its root takes the focus and
    /// the keys. A structural role - a <c>listitem</c>, an <c>article</c> - keeps the button.
    /// </remarks>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>
    /// Renders the card with no shadow and a primary border.
    /// </summary>
    /// <remarks>
    /// It is a shorthand: an explicit <see cref="Border"/> still wins over the border color it asks for.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Outlined { get; set; }

    /// <summary>
    /// The rel attribute of the stretched link of the card.
    /// </summary>
    /// <remarks>
    /// A card whose <see cref="Target"/> is <c>_blank</c> gets <c>noopener</c> added to whatever this says,
    /// which is what protects the page from reverse tabnabbing - unless this already says what the opener
    /// relationship should be: <see cref="BitLinkRels.NoOpener"/> and <see cref="BitLinkRels.NoReferrer"/>
    /// close it already, and <see cref="BitLinkRels.Opener"/> is the one way to ask for the opener back, so it
    /// leaves the card's new tab able to reach this page.
    /// </remarks>
    [Parameter, CallOnSet(nameof(OnSetHrefAndRel))]
    public BitLinkRels? Rel { get; set; }

    /// <summary>
    /// Lays the cover of the card after its content instead of before it.
    /// </summary>
    /// <remarks>
    /// A vertical card then wears its cover under the body rather than over the header, and a
    /// <see cref="Horizontal"/> one puts it on the trailing edge rather than the leading one. Only the order of the
    /// two changes; the cover is still full-bleed and still clipped to the corner of the card. It has nothing to
    /// reorder on a cover laid behind the content by <see cref="CoverOverlay"/>, which is not in the flow at all.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Reversed { get; set; }

    /// <summary>
    /// Lets the content of the card scroll inside it instead of growing past the height it was given.
    /// </summary>
    /// <remarks>
    /// It only means anything on a card whose height is bounded - by <see cref="Height"/>, by
    /// <see cref="MaxHeight"/> or by <see cref="FullHeight"/> in a container of a known height - and it is what
    /// keeps the header and the footer of such a card in place while only the body between them moves. On a card
    /// that is still a plain padded box it is the box itself that scrolls, since there is no body to scroll instead.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool ScrollableBody { get; set; }

    /// <summary>
    /// Whether the card is currently selected.
    /// </summary>
    /// <remarks>
    /// Binding it turns the card into a toggle the same way <see cref="OnClick"/> turns it into a button:
    /// clicking it flips the value, and the button stretched over the card reports it through <c>aria-pressed</c>.
    /// A card that is a button through <see cref="OnClick"/> reports the state through <c>aria-pressed</c> as well
    /// while it carries it, even where the app flips the value itself rather than binding it. A card splatted with a role that carries
    /// a selection of its own - <c>option</c>, <c>row</c>, <c>gridcell</c>, <c>tab</c>, <c>treeitem</c>,
    /// <c>columnheader</c>, <c>rowheader</c> - reports it through <c>aria-selected</c> instead, which is the state
    /// those roles answer to, and one splatted with <c>checkbox</c>, <c>switch</c>, <c>radio</c>,
    /// <c>menuitemcheckbox</c> or <c>menuitemradio</c> through <c>aria-checked</c>. A card with none of those roles
    /// has only the ring to show for it.
    /// </remarks>
    [Parameter, ResetClassBuilder, ResetStyleBuilder, TwoWayBound]
    public bool Selected { get; set; }

    /// <summary>
    /// The size of the card, which sets its padding, the gap between its parts and the type of its header.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over the <c>--bit-Card-*</c> size variables (padding, gap, title and subtitle font
    /// sizes, icon size); left unset, the card is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Removes the border-radius from the card, rendering it with sharp corners.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool Square { get; set; }

    /// <summary>
    /// Stops the propagation of the click event of the card.
    /// </summary>
    [Parameter] public bool StopPropagation { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the card.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitCardClassStyles? Styles { get; set; }

    /// <summary>
    /// The second line of the header of the card, under the title.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public string? Subtitle { get; set; }

    /// <summary>
    /// The target attribute of the stretched link of the card.
    /// </summary>
    /// <remarks>
    /// A <c>_blank</c> one adds <c>noopener</c> to the rel - see <see cref="Rel"/> for when it does not.
    /// </remarks>
    [Parameter, CallOnSet(nameof(OnSetHrefAndRel))]
    public string? Target { get; set; }

    /// <summary>
    /// The title of the card, rendered as the first line of its header.
    /// </summary>
    /// <remarks>
    /// It also names the stretched link of a card that has an <see cref="Href"/>, so a page full of linked
    /// cards reads as a list of the things they lead to rather than a list of identical links.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public string? Title { get; set; }

    /// <summary>
    /// The visual variant of the card, which only takes effect while a <see cref="Color"/> is set.
    /// </summary>
    /// <remarks>
    /// <strong>Fill</strong> paints the whole card in the role color, <strong>Outline</strong> keeps only the
    /// rule and the text in it, and <strong>Text</strong> drops the rule and the shadow too. The default is
    /// <strong>Fill</strong>.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitVariant? Variant { get; set; }

    /// <summary>
    /// Sets the width of the card explicitly.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public string? Width { get; set; }



    // A card only needs a class per breakpoint when its orientation is not the same at every width.
    private bool _IsResponsiveHorizontal => HorizontalXs.HasValue || HorizontalSm.HasValue || HorizontalMd.HasValue
                                         || HorizontalLg.HasValue || HorizontalXl.HasValue || HorizontalXxl.HasValue;

    // The orientation at each of the six breakpoints, carried up from the breakpoint below until a value of its own
    // replaces it, with Horizontal as the base of the chain - the same mobile first chain as BitStack's. Each band the
    // card is horizontal in is named as a class the stylesheet reads over that band alone, so a breakpoint that turns
    // the card back has nothing to undo: the rules of a horizontal card simply stop matching there. A card that comes
    // out the same at every width says so once, as a card that never asked for a breakpoint does.
    private string _HorizontalClasses
    {
        get
        {
            if (_IsResponsiveHorizontal is false) return Horizontal ? "bit-crd-hrz" : string.Empty;

            (string Breakpoint, bool? Horizontal)[] breakpoints =
            [
                ("xs", HorizontalXs),
                ("sm", HorizontalSm),
                ("md", HorizontalMd),
                ("lg", HorizontalLg),
                ("xl", HorizontalXl),
                ("xxl", HorizontalXxl)
            ];

            var horizontal = Horizontal;
            var bands = new List<string>(breakpoints.Length);

            foreach (var (breakpoint, value) in breakpoints)
            {
                horizontal = value ?? horizontal;

                if (horizontal)
                {
                    bands.Add(breakpoint);
                }
            }

            if (bands.Count == 0) return string.Empty;

            if (bands.Count == breakpoints.Length) return "bit-crd-hrz";

            return string.Join(' ', bands.Select(b => $"bit-crd-hrz-{b}"));
        }
    }



    /// <summary>
    /// Gives focus to the card.
    /// </summary>
    /// <remarks>
    /// What takes the focus is whatever the card made focusable: the link or the button stretched over a linked
    /// or a clickable card, and the root of a card splatted with a role of its own or given a tab index of its
    /// own. A card that is none of those has nothing to focus.
    /// </remarks>
    public ValueTask FocusAsync() => _HasStretchedControl ? _stretchedRef.FocusAsync() : RootElement.FocusAsync();



    protected override string RootElementClass => "bit-crd";

    // The root of a clickable card splatted with a role of its own is the control, so it answers the keys a
    // button answers: Enter as the key goes down, Space as it comes back up, and neither one scrolling the page.
    // That is wired up in the browser, where a key pressed on the card itself can be told apart from one pressed
    // on a control it holds - which a Blazor keydown handler cannot see, nor prevent the default of per key. The
    // root is the same element for as long as its tag stays the same, so it is registered once per root element,
    // the first time that root is a control; once registered it only ever turns a key pressed on the root into a
    // click, and a root that stopped being a control is no longer focusable for one to be pressed on. A new Element
    // replaces the root with a new element, which is registered again. The stretched button of every other
    // clickable card is a native one and needs none of this.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (_IsRootControl is false || _buttonKeysRegistered) return;

        _buttonKeysRegistered = true;

        try
        {
            await _js.BitUtilsRegisterButtonKeys(RootElement);
        }
        catch (JSDisconnectedException) { } // the circuit is gone, there is nothing left to answer a key
    }

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // The accent classes carry an "acc" of their own, which keeps the per-role vocabulary the Color parameter's. Like
        // the Color, an unset Accent publishes nothing, which leaves the bar to --bit-Card-accent-color, or to no bar at all.
        parts.Add(BitCssClasses.Color(Accent, "bit-crd-acc"));

        // The background and the border classes carry a leading "b" so that the whole per-role vocabulary of
        // the theme (pbg, sbg, tbg, pbr, sbr, tbr, ...) stays free for the Color parameter below, the same way
        // BitDropMenu names the two apart.
        parts.Add(Background switch
        {
            BitColorKind.Primary => "bit-crd-bpg",
            BitColorKind.Secondary => "bit-crd-bsg",
            BitColorKind.Tertiary => "bit-crd-btg",
            BitColorKind.Transparent => "bit-crd-brg",
            _ => string.Empty
        });

        parts.Add(Border switch
        {
            BitColorKind.Primary => "bit-crd-brd bit-crd-bpr",
            BitColorKind.Secondary => "bit-crd-brd bit-crd-bsr",
            BitColorKind.Tertiary => "bit-crd-brd bit-crd-btr",
            BitColorKind.Transparent => "bit-crd-brd bit-crd-brr",
            _ => string.Empty
        });

        parts.Add(BitCssClasses.Color(Color, "bit-crd"));

        // The variant classes are named apart from the Outlined shorthand, which already holds bit-crd-otl.
        // A variant paints in a role color, so it only means anything once there is a role to paint in.
        if ((Color.HasValue is false) is false)
        {
            parts.Add(Variant switch
            {
                BitVariant.Fill => "bit-crd-vfl",
                BitVariant.Outline => "bit-crd-vot",
                BitVariant.Text => "bit-crd-vtx",
                _ => "bit-crd-vfl"
            });
        }

        parts.Add(Size switch
        {
            BitSize.Small => "bit-crd-sm",
            BitSize.Medium => "bit-crd-md",
            BitSize.Large => "bit-crd-lg",
            // Like the Background, Border and Color above, an unset Size publishes nothing, which is what lets the
            // stylesheet tell a default from a choice: the public --bit-Card-* variables restyle the medium card and
            // never an explicit size.
            _ => string.Empty
        });

        parts.Add(FullSize || FullHeight, "bit-crd-fhe");
        parts.Add(FullSize || FullWidth, "bit-crd-fwi");

        if (Elevation is >= 0 and <= 24)
        {
            parts.Add($"bit-crd-e{Elevation}");
        }

        parts.Add(_IsSectioned, "bit-crd-sct");

        // A card whose orientation answers to the width of the window is handed one class per breakpoint band it is
        // horizontal in instead, which the stylesheet reads inside that band alone.
        parts.Add(_HorizontalClasses);

        parts.Add(Reversed, "bit-crd-rev");

        parts.Add(Divider, "bit-crd-dvd");

        parts.Add(CoverOverlay, "bit-crd-ovl");

        parts.Add(CoverRatio.HasValue(), "bit-crd-cra");

        parts.Add(_IsLink || _IsButton, "bit-crd-int");

        // A card that is a button - through its root or through the button stretched over it - is pressed through
        // the root itself, since that button lets the pointer through; a linked card only through its anchor.
        parts.Add(_IsButton, "bit-crd-btn");

        parts.Add(Hoverable, "bit-crd-hov");

        parts.Add(Loading, "bit-crd-ldg");

        parts.Add(ScrollableBody, "bit-crd-scb");

        if (Selected)
        {
            parts.Add($"bit-crd-sel {Classes?.Selected}");
        }

        parts.Add(NoPadding, "bit-crd-npd");

        parts.Add(NoShadow, "bit-crd-nsd");

        parts.Add(Outlined, "bit-crd-otl");

        parts.Add(Square, "bit-crd-sqr");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (Selected)
        {
            parts.Add(Styles?.Selected);
        }

        if (Height.HasNoValue() is false)
        {
            parts.Add($"height:{Height}");
        }

        if (Width.HasNoValue() is false)
        {
            parts.Add($"width:{Width}");
        }

        if (MinHeight.HasNoValue() is false)
        {
            parts.Add($"min-height:{MinHeight}");
        }

        if (MinWidth.HasNoValue() is false)
        {
            parts.Add($"min-width:{MinWidth}");
        }

        if (MaxHeight.HasNoValue() is false)
        {
            parts.Add($"max-height:{MaxHeight}");
        }

        if (MaxWidth.HasNoValue() is false)
        {
            parts.Add($"max-width:{MaxWidth}");
        }

        if (ImageHeight.HasNoValue() is false)
        {
            parts.Add($"--bit-crd-img-height:{ImageHeight}");
        }

        if (ImagePosition.HasNoValue() is false)
        {
            parts.Add($"--bit-crd-img-position:{ImagePosition}");
        }

        if (CoverWidth.HasNoValue() is false)
        {
            parts.Add($"--bit-crd-cvr-width:{CoverWidth}");
        }

        if (CoverRatio.HasNoValue() is false)
        {
            parts.Add($"--bit-crd-cvr-ratio:{CoverRatio}");
        }
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        var element = ResolveContentElement(Element, "div");
        if (_UnsupportedElements.Contains(element))
        {
            element = "div";
        }

        // The render tree replaces an element whose tag changed, so the root is a new element from here on and has
        // none of the button keys the last one was given, even where it was not a control when it was replaced.
        if (string.Equals(element, _element, StringComparison.Ordinal) is false)
        {
            _element = element;
            _buttonKeysRegistered = false;
        }

        var classState = (_IsSectioned, _IsLink || _IsButton, _IsButton);
        if (_classState != classState)
        {
            _classState = classState;

            ClassBuilder.Reset();
        }

        base.OnParametersSet();
    }



    private async Task HandleOnClick(MouseEventArgs e)
    {
        if (Disabled) return;

        // Only a card that is a button toggles. A linked card navigates away on the same click, and it is the
        // only kind whose pressed state is never reported - aria-pressed belongs to a button - so flipping
        // Selected there would change the card silently on its way off the page.
        if (_IsButton && _IsToggle)
        {
            await AssignSelected(Selected is false);
        }

        await OnClick.InvokeAsync(e);
    }

    internal void OnSetHrefAndRel()
    {
        // noopener protects against reverse-tabnabbing when opening the link in a new browsing context, so it
        // is added to whatever rel the card was given rather than left to it - a Rel of NoFollow alone is about
        // crawling and says nothing about the opener.
        _rel = BitNewTabUtils.ResolveRel(Href, Rel, Target);
    }



    // A stretched link or button with nothing else to be named by is labelled by the root (aria-labelledby).
    internal override bool _NeedsRootId => _HasStretchedControl;

    // An in-page href names the page it is on (see BitInPageHref), any other one is rendered as it is.
    private string? ResolveHref(string? href)
        => BitInPageHref.IsInPage(href) ? (_inPageHref ??= new(_serviceProvider, () => InvokeAsync(StateHasChanged))).Resolve(href!) : href;


    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _inPageHref?.Dispose();

        await base.DisposeAsync(disposing);
    }
}
