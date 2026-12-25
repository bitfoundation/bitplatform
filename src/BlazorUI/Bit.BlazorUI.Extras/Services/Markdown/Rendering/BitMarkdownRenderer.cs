using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI;

/// <summary>
/// Walks an AST and dispatches each node to a matching <see cref="BitMarkdownNodeRenderer"/>.
/// Renderers are probed in reverse registration order, so the last renderer registered for a
/// node type wins, allowing pipeline extensions to override the core renderers.
/// </summary>
public sealed class BitMarkdownRenderer
{
    private readonly IReadOnlyList<BitMarkdownNodeRenderer> _renderers;

    /// <summary>Creates a renderer that writes its own words in English.</summary>
    public BitMarkdownRenderer(IReadOnlyList<BitMarkdownNodeRenderer> renderers)
        : this(renderers, BitMarkdownStrings.Default)
    {
    }

    /// <summary>Creates a renderer that writes its own words from <paramref name="strings"/>.</summary>
    public BitMarkdownRenderer(IReadOnlyList<BitMarkdownNodeRenderer> renderers, BitMarkdownStrings strings)
    {
        _renderers = renderers;
        Strings = strings ?? BitMarkdownStrings.Default;
    }

    /// <summary>
    /// The words the renderers write themselves - alert titles, footnote back-links, the accessible
    /// names of the regions and controls the markup adds. A renderer reads them from here rather
    /// than hard-coding English.
    /// </summary>
    public BitMarkdownStrings Strings { get; }

    /// <summary>
    /// The address of the page the output is placed in, without a fragment. When set, an in-page
    /// destination (<c>#id</c>) is written as this address followed by the fragment.
    /// </summary>
    /// <remarks>
    /// A bare <c>#id</c> is resolved against the document's <c>&lt;base href&gt;</c>, not against the
    /// page, so in an app whose base is <c>/</c> every footnote, permalink and in-page link on any
    /// other page would lead to the home page instead. Leave it <c>null</c> where the page is the
    /// base address itself, or where no <c>&lt;base&gt;</c> is in play.
    /// </remarks>
    public string? DocumentUrl { get; init; }

    /// <summary>
    /// When <c>true</c>, every block of text - paragraph, heading, list item, table cell,
    /// definition term and description, alert and container title, caption - is written with
    /// <c>dir="auto"</c>, so each takes the direction of its own text - what a document mixing
    /// right-to-left and left-to-right languages needs, since one direction for the whole document
    /// lays out every block written in the other backwards. A block of blocks (a list, a quote, a table,
    /// an alert) is written with the direction its content starts in, a block with no letters in it (a
    /// number) takes the direction around it, and code and math are left to right. Defaults to <c>false</c>.
    /// </summary>
    public bool AutoDirection { get; init; }

    // The direction of a block holding text of its own, which the browser reads off it. One with nothing to read a
    // direction from says nothing: the browser would take it for left to right, and a number in a right-to-left table
    // would leave the edge the cells around it are on.
    internal void AddTextDirection(RenderTreeBuilder builder, int sequence, IEnumerable<BitMarkdownNode> inlines)
    {
        if (AutoDirection && BitMarkdownTextDirection.Of(inlines, this) is not null)
            builder.AddAttribute(sequence, "dir", "auto");
    }

    // Writes the text of a block AddTextDirection was called for. One with no letters in it stays on the side of what is
    // around it, but its characters keep the order they were written in: "-5" in a right-to-left table would read "5-".
    // The checkbox a task opens with and the permalink a heading ends with are laid out by the block, so they stay out of it.
    // The sequence number is a literal of the call site, as those of the two helpers below are.
#pragma warning disable ASP0006
    internal void WriteText(RenderTreeBuilder builder, int sequence, IReadOnlyList<BitMarkdownNode> inlines)
    {
        if (AutoDirection is false
            || BitMarkdownTextDirection.Of(inlines, this) is not null
            || BitMarkdownTextDirection.IsReorderable(inlines) is false)
        {
            WriteNodes(builder, inlines);
            return;
        }

        int start = inlines[0] is BitMarkdownTaskCheckboxNode ? 1 : 0;
        int end = inlines[^1] is BitMarkdownHeadingAnchorNode ? inlines.Count - 1 : inlines.Count;

        WriteNodes(builder, inlines.Take(start));
        builder.OpenElement(sequence, "bdi");
        builder.AddAttribute(sequence + 1, "dir", "ltr");
        WriteNodes(builder, inlines.Skip(start).Take(end - start));
        builder.CloseElement();
        WriteNodes(builder, inlines.Skip(end));
    }
#pragma warning restore ASP0006

    // The direction of a block holding other blocks. The browser's dir="auto" passes over every element with a dir of
    // its own, so it would find nothing to read in one and take it for left to right: a right-to-left list would keep its
    // indent on the left, away from its markers.
    internal void AddContentDirection(RenderTreeBuilder builder, int sequence, BitMarkdownNode block)
    {
        if (AutoDirection && BitMarkdownTextDirection.Of(block, this) is { } direction)
            builder.AddAttribute(sequence, "dir", direction);
    }

    // A list whose items do not all read the way it does. The marker of an item is on the side the item starts on, and
    // the room for it on the side the list does, so the stylesheet gives such a list room on both.
    internal bool HasMixedDirections(BitMarkdownNode list, IEnumerable<BitMarkdownNode> items)
        => AutoDirection
           && BitMarkdownTextDirection.Of(list, this) is { } direction
           && items.Any(item => BitMarkdownTextDirection.Of(item, this) is { } own && own != direction);

    internal const string MixedDirectionsClass = "bit-mdv-mixed-directions";

    // Code and math are left to right whatever the text around them, so neither takes the direction of a quote or a list
    // item it is in.
    internal void AddCodeDirection(RenderTreeBuilder builder, int sequence)
    {
        if (AutoDirection)
            builder.AddAttribute(sequence, "dir", "ltr");
    }

    /// <summary>
    /// When <c>true</c>, the text the renderers write for assistive technology alone (the
    /// <see cref="BitMarkdownStrings.NewTab"/> notice, the footnotes heading) carries the declarations
    /// that hide it in a <c>style</c> attribute of its own, so output read without the viewer's
    /// stylesheet - an email, a static file, markup placed outside a <c>bit-mdv</c> root - does not
    /// show it. Leave it <c>false</c> where the stylesheet is in play: a strict
    /// Content-Security-Policy refuses inline styles. Defaults to <c>false</c>.
    /// </summary>
    public bool Standalone { get; init; }

    /// <summary>
    /// Returns the destination to write for <paramref name="url"/>: an in-page one (<c>#id</c>)
    /// prefixed with <see cref="DocumentUrl"/>, anything else unchanged.
    /// </summary>
    public string ResolveInPageUrl(string url)
    {
        if (string.IsNullOrEmpty(DocumentUrl) || string.IsNullOrEmpty(url) || url[0] != '#') return url;

        return DocumentUrl + url;
    }

    // The sequence numbers of these two helpers are offsets from a literal each call site passes, so every one of them
    // is still fixed to the source position it is written at, which is all ASP0006 is there to ensure.
#pragma warning disable ASP0006
    /// <summary>
    /// Writes the <see cref="BitMarkdownStrings.NewTab"/> notice a link opening in a new tab ends with:
    /// text a screen reader reads as part of the link's name, which takes no room on the page and is
    /// left out of what a reader copies. Call it as the last thing inside the <c>&lt;a&gt;</c>.
    /// </summary>
    /// <param name="builder">The builder the link is being written to.</param>
    /// <param name="sequence">
    /// The first of the four sequence numbers the notice takes, a literal fixed to the call site.
    /// </param>
    public void WriteNewTabNotice(RenderTreeBuilder builder, int sequence)
    {
        if (string.IsNullOrEmpty(Strings.NewTab)) return;

        builder.OpenElement(sequence, "span");
        AddScreenReaderOnly(builder, sequence + 1, "bit-mdv-new-tab");
        // The space keeps the notice a word apart in the accessible name, which runs inline text together.
        builder.AddContent(sequence + 3, " " + Strings.NewTab);
        builder.CloseElement();
    }

    /// <summary>
    /// Marks the element just opened as text for assistive technology alone: gives it
    /// <paramref name="className"/>, which the viewer's stylesheet hides it by, and - when
    /// <see cref="Standalone"/> - the same declarations inline.
    /// </summary>
    /// <param name="builder">The builder the element is being written to.</param>
    /// <param name="sequence">
    /// The first of the two sequence numbers the attributes take, a literal fixed to the call site.
    /// </param>
    /// <param name="className">The class the stylesheet hides the element by.</param>
    public void AddScreenReaderOnly(RenderTreeBuilder builder, int sequence, string className)
    {
        builder.AddAttribute(sequence, "class", className);
        if (Standalone)
        {
            builder.AddAttribute(sequence + 1, "style", ScreenReaderOnlyStyle);
        }
    }
#pragma warning restore ASP0006

    // What the .bit-mdv-sr-only rule of BitMarkdownViewer.scss compiles to - the visually-hidden mixin of
    // functions.scss and the user-select after it - written out for a page without the stylesheet.
    // BitVisuallyHiddenContractTests compares the two declaration by declaration, so the mixin cannot change
    // without this changing with it.
    private const string ScreenReaderOnlyStyle = "border:0;padding:0;width:1px;height:1px;margin:-1px;overflow:hidden;position:absolute;white-space:nowrap;clip:rect(0 0 0 0);clip-path:inset(50%);user-select:none;-webkit-user-select:none";

    /// <summary>Renders a sequence of nodes.</summary>
    public void WriteNodes(RenderTreeBuilder builder, IEnumerable<BitMarkdownNode> nodes)
    {
        foreach (var node in nodes)
            WriteNode(builder, node);
    }

    /// <summary>Renders a single node using the matching renderer (last registered wins).</summary>
    public void WriteNode(RenderTreeBuilder builder, BitMarkdownNode node)
    {
        var renderer = FindRenderer(node) ?? throw new InvalidOperationException(
            $"No renderer registered for node type '{node.GetType().Name}'. " +
            "Register a BitMarkdownNodeRenderer for it via the pipeline builder.");

        renderer.Write(this, builder, node);
    }

    // Whether what a node looks like is up to the app - a renderer of its own, a template of the viewer - so it may hold
    // a text the document does not. A code block's template is left out: it is drawn into an element with a direction.
    internal bool IsDrawnByTheApp(BitMarkdownNode node) => FindRenderer(node) switch
    {
        null => node.GetType().Assembly != typeof(BitMarkdownNode).Assembly,
        BitMarkdownViewerTemplateRenderer => node is not BitMarkdownCodeBlockNode,
        var renderer => renderer.GetType().Assembly != typeof(BitMarkdownRenderer).Assembly
    };

    private BitMarkdownNodeRenderer? FindRenderer(BitMarkdownNode node)
    {
        for (int i = _renderers.Count - 1; i >= 0; i--)
        {
            if (_renderers[i].Accept(node)) return _renderers[i];
        }

        return null;
    }
}
