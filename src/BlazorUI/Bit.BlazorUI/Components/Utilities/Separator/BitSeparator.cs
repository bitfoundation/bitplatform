using System.Globalization;
using Microsoft.AspNetCore.Components.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// A Separator is a component that visually separates content into groups.
/// </summary>
/// <remarks>
/// The line runs horizontally across its container unless <see cref="Vertical"/> stands it up, and any
/// <see cref="ChildContent"/> - a label, an icon - sits in the line where <see cref="AlignContent"/> puts
/// it, nudged from the edge by <see cref="ContentOffset"/>. The rule is then drawn as the two segments
/// flanking that content rather than as one line behind it, so the content needs no background of its own
/// to be readable and the separator stays right over a gradient, a picture or any surface tier.
/// The line itself is drawn by the theme and restyled through <see cref="LineStyle"/>, <see cref="Size"/>,
/// <see cref="Thickness"/> and <see cref="Color"/>, while <see cref="Background"/> and <see cref="Border"/>
/// keep it on the neutral surface tiers, <see cref="Inset"/> holds it off the ends of its container and
/// <see cref="Fade"/> runs it out toward its ends.
/// The public <c>--bit-Separator-*</c> CSS variables re-skin what the theme would otherwise decide, and a
/// <see cref="BitParams"/> ancestor sets the defaults of every separator under it.
/// <br />
/// To assistive technologies the root reports itself as a separator, named by its content or by an
/// <see cref="BitComponentBase.AriaLabel"/>; a separator that is only visual sugar opts out of being
/// announced at all through <see cref="Decorative"/>.
/// </remarks>
public partial class BitSeparator : BitComponentBase
{
    private const string DefaultElement = "div";



    private string _element = DefaultElement;

    private string _contentId => $"{_Id}-cnt";

    private string? _role => Decorative ? "none" : "separator";

    // aria-orientation implicitly defaults to horizontal on the separator role, so only vertical needs saying.
    private string? _ariaOrientation => Decorative is false && Vertical ? "vertical" : null;



    /// <summary>
    /// Gets or sets the cascading parameters for the separator component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple separator components
    /// through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitSeparatorParams.ParamName)]
    public BitSeparatorParams? CascadingParameters { get; set; }



    /// <summary>
    /// Where the content should be aligned along the line of the separator (default is the middle of it).
    /// </summary>
    /// <remarks>
    /// Only <see cref="BitPlacement.Start"/>, <see cref="BitPlacement.Center"/> and
    /// <see cref="BitPlacement.End"/> mean anything here; every other placement centers the content. The two
    /// logical values follow the axis the separator runs along: on a horizontal separator Start is the left in
    /// LTR and the right in RTL, and on a vertical one it is the top in either.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? AlignContent { get; set; }

    /// <summary>
    /// Renders the separator with auto width or height.
    /// </summary>
    /// <remarks>
    /// A horizontal separator is as wide as its container and a vertical one as tall - a vertical separator
    /// even stretches to the height of the flex row it stands in. This lets it size to its content instead,
    /// which is what a separator that should follow its flex container's align-items wants.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public bool AutoSize { get; set; }

    /// <summary>
    /// The color kind of the background of the content of the separator.
    /// </summary>
    /// <remarks>
    /// The rule is drawn as two segments flanking the content, so the content needs no background to be
    /// readable; this paints one behind it anyway, for content that should read as a chip on a surface of
    /// its own. It defaults to transparent, which lets whatever the separator is drawn on show through.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColorKind? Background { get; set; }

    /// <summary>
    /// The color kind of the line of the separator, out of the neutral border tiers of the theme.
    /// </summary>
    /// <remarks>
    /// This picks between the neutral strengths of the theme; <see cref="Color"/> paints the line in one of
    /// the theme's roles instead, and wins where both are set.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColorKind? Border { get; set; }

    /// <summary>
    /// The content of the Separator, it can be any custom tag or text.
    /// </summary>
    /// <remarks>
    /// It sits between the two segments of the line, where <see cref="AlignContent"/> puts it, and it also
    /// names the separator to assistive technologies - the children of a separator are presentational, so
    /// the name is wired through aria-labelledby rather than read out of the line. For the same reason
    /// nothing focusable belongs in here: a link or a button inside a separator is announced by neither its
    /// own role nor its own name. Content that has to be interactive belongs beside the separator, or in a
    /// <see cref="Decorative"/> one, which is not a separator to assistive technologies at all.
    /// </remarks>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the separator.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitSeparatorClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the line of the separator.
    /// </summary>
    /// <remarks>
    /// Setting it paints the line in one of the roles of the theme instead of in the neutral border colors,
    /// so every preset and both schemes re-skin it. It wins over <see cref="Border"/>, which picks between
    /// the neutral tiers.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The offset of the content from the edge of the line it is aligned to, as any CSS length.
    /// </summary>
    /// <remarks>
    /// It only means anything while <see cref="AlignContent"/> is Start or End - centered content has no
    /// edge to be offset from. It is the length of the short segment of the line before the content, so a
    /// percentage measures against the length of the separator whichever way it runs. It is direction-aware
    /// on a horizontal separator, and on a vertical one it pushes the content down from the top or up from
    /// the bottom.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public string? ContentOffset { get; set; }

    /// <summary>
    /// Removes the separator from the accessibility tree, for a separator that is purely visual.
    /// </summary>
    /// <remarks>
    /// A page can carry many rules that mean nothing - each announced as "separator" is noise to a screen
    /// reader. A decorative separator keeps its looks and reports itself as none - hidden outright while it has
    /// no content; one that genuinely splits content into groups is left announced, and content given to a
    /// decorative separator is read as plain text in the flow rather than as the name of anything.
    /// </remarks>
    [Parameter] public bool Decorative { get; set; }

    /// <summary>
    /// The custom html element used for the root node. The default is "div".
    /// </summary>
    /// <remarks>
    /// A list or a menu may only hold its items, so the separator between two of them has to be one: an "li"
    /// is what keeps a <c>ul</c> valid, and it still reports itself as a separator rather than as an item, so
    /// a screen reader never counts it as one. A menu or a toolbar owns separators, so one there stays
    /// announced, while a plain list owns nothing but items, so one there is <see cref="Decorative"/>.
    /// The value is used as written and only while it is a name a tag can have and one that can hold content;
    /// anything else - a void element such as "hr" included - falls back to "div".
    /// </remarks>
    [Parameter] public string? Element { get; set; }

    /// <summary>
    /// Fades the line out toward its ends.
    /// </summary>
    /// <remarks>
    /// Each segment beside the content is drawn in full where it meets the content and fades away toward its outer
    /// end, so the two mirror each other around the content; a separator without content fades toward both of its
    /// ends. The outer ends follow the reading direction on a horizontal separator, and a vertical one fades up and
    /// down. It is a mask over the line, so it fades whatever the line is painted with - the <see cref="Color"/>, the
    /// <see cref="LineStyle"/>, the <c>--bit-Separator-line-background</c> variable. In a forced-colors mode, and for
    /// a reader who asked the system for more contrast, the line is drawn in full.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Fade { get; set; }

    /// <summary>
    /// Holds the separator off the ends of its container: one CSS length for both ends, or two for the start
    /// and the end.
    /// </summary>
    /// <remarks>
    /// An inset rule is what separates the rows of a list without cutting across the gutter the rows are
    /// indented by - the divider under an avatar row starts where the text does, which is "3rem 0". It
    /// shortens a horizontal separator at its start and its end, which follow the reading direction, and a
    /// vertical one at the top and the bottom. It is padding, so a percentage measures against the width of
    /// the container whichever way the separator runs, which is what CSS does with every percentage padding;
    /// a vertical separator wants an absolute length.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public string? Inset { get; set; }

    /// <summary>
    /// The style the line of the separator is drawn in: solid, dashed, dotted or double.
    /// </summary>
    /// <remarks>
    /// A double line needs at least three pixels of <see cref="Thickness"/> to have room for its gap, and
    /// the dots of a hairline dotted line barely read without one either.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitLineStyle? LineStyle { get; set; }

    /// <summary>
    /// The size of the line of the separator, out of the sizes of the theme.
    /// </summary>
    /// <remarks>
    /// Small is the hairline every divider of the theme is drawn at, and each step up multiplies it, so a
    /// preset that thins its hairline thins the whole scale with it. <see cref="Thickness"/> sets a length
    /// of its own instead, and wins where both are set.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the separator.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitSeparatorClassStyles? Styles { get; set; }

    /// <summary>
    /// The thickness of the line of the separator, as any CSS length.
    /// </summary>
    /// <remarks>
    /// Leaving it unset keeps the line at the weight of the current <see cref="Size"/>, which starts at the
    /// hairline the theme draws every divider at. A heavier rule used as a section break is what this is
    /// for - and the dots of a one-pixel dotted line barely read without it.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public string? Thickness { get; set; }

    /// <summary>
    /// Whether the element is a vertical separator.
    /// </summary>
    /// <remarks>
    /// A vertical separator stretches to the height of the flex row it stands in and takes it from its
    /// container anywhere else, but is never shorter than a line of text - so it stands between runs of text
    /// as readily as between the items of a toolbar.
    /// </remarks>
    [Parameter, ResetClassBuilder, ResetStyleBuilder]
    public bool Vertical { get; set; }



    protected override string RootElementClass => "bit-spr";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(AlignContent switch
        {
            BitPlacement.Start => "bit-spr-srt",
            BitPlacement.End => "bit-spr-end",
            _ => "bit-spr-ctr"
        });

        // The background and the border kind classes carry a leading "b" so that the whole per-role vocabulary
        // of the theme (pri, pbg, pbr, ...) stays free for the Color parameter below, the same way BitCard
        // names the two apart.
        parts.Add(Background switch
        {
            BitColorKind.Primary => "bit-spr-bpg",
            BitColorKind.Secondary => "bit-spr-bsg",
            BitColorKind.Tertiary => "bit-spr-btg",
            BitColorKind.Transparent => "bit-spr-brg",
            _ => null
        });

        parts.Add(Border switch
        {
            BitColorKind.Primary => "bit-spr-bpr",
            BitColorKind.Secondary => "bit-spr-bsr",
            BitColorKind.Tertiary => "bit-spr-btr",
            BitColorKind.Transparent => "bit-spr-brr",
            _ => null
        });

        parts.Add(Color switch
        {
            BitColor.Primary => "bit-spr-pri",
            BitColor.Secondary => "bit-spr-sec",
            BitColor.Tertiary => "bit-spr-ter",
            BitColor.Info => "bit-spr-inf",
            BitColor.Success => "bit-spr-suc",
            BitColor.Warning => "bit-spr-wrn",
            BitColor.SevereWarning => "bit-spr-swr",
            BitColor.Error => "bit-spr-err",
            BitColor.PrimaryBackground => "bit-spr-pbg",
            BitColor.SecondaryBackground => "bit-spr-sbg",
            BitColor.TertiaryBackground => "bit-spr-tbg",
            BitColor.PrimaryForeground => "bit-spr-pfg",
            BitColor.SecondaryForeground => "bit-spr-sfg",
            BitColor.TertiaryForeground => "bit-spr-tfg",
            BitColor.PrimaryBorder => "bit-spr-pbr",
            BitColor.SecondaryBorder => "bit-spr-sbr",
            BitColor.TertiaryBorder => "bit-spr-tbr",
            _ => null
        });

        parts.Add(Fade, "bit-spr-fad");

        parts.Add(LineStyle switch
        {
            BitLineStyle.Solid => "bit-spr-sld",
            BitLineStyle.Dashed => "bit-spr-dsh",
            BitLineStyle.Dotted => "bit-spr-dot",
            BitLineStyle.Double => "bit-spr-dbl",
            _ => null
        });

        parts.Add(Size switch
        {
            BitSize.Small => "bit-spr-sm",
            BitSize.Medium => "bit-spr-md",
            BitSize.Large => "bit-spr-lg",
            _ => null
        });

        parts.Add(Vertical ? "bit-spr-vrt" : "bit-spr-hrz");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        // A vertical separator stretches to the height of the flex row it stands in; sizing to the content
        // means opting out of that stretch as well as out of taking the height of a container that has one.
        if ((AutoSize is false) is false)
        {
            parts.Add(Vertical ? "height:auto;align-self:auto" : "width:auto");
        }

        if (Thickness.HasNoValue() is false)
        {
            parts.Add($"--bit-spr-siz:{Thickness}");
        }

        if (ContentOffset.HasNoValue() is false)
        {
            parts.Add($"--bit-spr-ofs:{ContentOffset}");
        }

        if (Inset.HasNoValue() is false)
        {
            parts.Add($"--bit-spr-ins:{Inset}");
        }
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        // The element only changes with the parameters, so it is resolved here rather than on every render.
        _element = ResolveContentElement(Element, DefaultElement);

        base.OnParametersSet();
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var ariaLabel = GetAriaLabel();

        builder.OpenElement(0, _element);
        // The splatted attributes come first so everything the component builds itself is written over them. The values
        // it would otherwise write as null are resolved against them, since a null written over a splatted attribute
        // does not leave that attribute alone - it removes it.
        builder.AddMultipleAttributes(1, RuntimeHelpers.TypeCheck(SplattedHtmlAttributes));
        builder.AddAttribute(2, "id", Id.HasValue() ? Id : (GetSplattedAttribute("id") ?? _RootId));
        builder.AddAttribute(3, "role", _role);
        // An empty decorative separator has nothing to say at all, so it is hidden outright rather than only stripped
        // of its role: that also keeps it out of what a list owns when it stands as an "li" between the list's items.
        // One with content keeps the content readable, and an aria-hidden the page splats on is kept as written.
        if (Decorative && ChildContent is null && GetSplattedAttribute("aria-hidden") is null)
        {
            builder.AddAttribute(4, "aria-hidden", "true");
        }
        builder.AddAttribute(5, "aria-label", ariaLabel);
        builder.AddAttribute(6, "aria-labelledby", GetAriaLabelledby(ariaLabel));
        builder.AddAttribute(7, "aria-orientation", _ariaOrientation ?? (Decorative ? null : GetSplattedAttribute("aria-orientation")));
        builder.AddAttribute(8, "style", JoinStyles(GetSplattedAttribute("style"), StyleBuilder.Value));
        builder.AddAttribute(9, "class", JoinClasses(ClassBuilder.Value, GetSplattedAttribute("class")));
        builder.AddAttribute(10, "dir", Dir.ToHtmlDir() ?? GetSplattedAttribute("dir"));
        builder.AddElementReferenceCapture(11, v => RootElement = v);

        if (ChildContent is not null)
        {
            builder.OpenElement(12, "div");
            builder.AddAttribute(13, "id", _contentId);
            builder.AddAttribute(14, "style", Styles?.Content);
            builder.AddAttribute(15, "class", $"bit-spr-cnt {Classes?.Content}".TrimEnd());
            builder.AddContent(16, ChildContent);
            builder.CloseElement();
        }

        builder.CloseElement();

        base.BuildRenderTree(builder);
    }



    // A name splatted on as a plain aria-label is kept as written, whichever way the page cased it, while a decorative
    // separator is not a separator to name at all.
    private string? GetAriaLabel()
    {
        if (Decorative) return null;

        return ResolveAriaLabel();
    }

    // The children of a separator are presentational to assistive technologies, so the content names the
    // separator through aria-labelledby rather than being read out of it - unless an aria-label already does.
    // An aria-labelledby the page splats on names it after something elsewhere on the page, and is kept as
    // written, while a decorative separator is not a separator to name at all.
    private string? GetAriaLabelledby(string? ariaLabel)
    {
        if (Decorative) return null;

        if (GetSplattedAttribute("aria-labelledby") is { Length: > 0 } ids) return ids;

        return ChildContent is not null && ariaLabel.HasNoValue() ? _contentId : null;
    }
}
