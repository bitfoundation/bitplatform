namespace Bit.BlazorUI;

/// <summary>
/// BitAiJsonView renders a JSON value as a collapsible tree.
/// </summary>
/// <remarks>
/// Used wherever the AI components have structured data and no better renderer: tool arguments, tool results,
/// structured outputs. Large containers start collapsed so a thousand-row result does not push the rest of the
/// conversation off screen. A node is identified by its path from the root, so toggling one array item, or one of two
/// same-named keys in different branches, never toggles the others.
/// </remarks>
public partial class BitAiJsonView : BitAiComponentBase
{
    // What the user toggled away from the default, by path. Kept apart rather than as one "open" set so a container
    // that has not been touched keeps following DefaultExpandDepth and LargeContainerSize when those change.
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    // Held in a field rather than created per render, so the diff keeps being handed the same delegate.
    private readonly RenderFragment _renderRoot;
    // The node of the value, and the element it last read (see Root).
    private Node? _root;
    private BitAiBuiltFrom _rootFrom;
    // A count of the toggles, which the tree is drawn again for (see ShouldRender).
    private int _toggles;
    // What the tree was last drawn from (see ShouldRender), noted as each render starts.
    private RenderInputs _renderedFrom;
    private BitAiBuiltFrom _drawnValue;
    private int _drawnToggles;
    // The classes of the parts, each the view's own joined with the one given for it, made once per parameter pass
    // rather than once per node.
    private PartClasses _classes = PartClasses.Of(null);



    public BitAiJsonView()
    {
        _renderRoot = BuildRoot;
    }



    /// <summary>
    /// Gets or sets the cascading parameters for the JSON view component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple JSON view components
    /// through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiJsonViewParams.ParamName)]
    public BitAiJsonViewParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the JSON view.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiJsonViewClassStyles? Classes { get; set; }

    /// <summary>
    /// How many levels of the tree are expanded before the containers below them start collapsed.
    /// <br />
    /// The default value is <strong>2</strong>.
    /// </summary>
    [Parameter] public int DefaultExpandDepth { get; set; } = 2;

    /// <summary>
    /// The number of entries past which a container starts collapsed whatever its depth.
    /// <br />
    /// The default value is <strong>24</strong>.
    /// </summary>
    [Parameter] public int LargeContainerSize { get; set; } = 24;

    /// <summary>
    /// Custom CSS styles for different parts of the JSON view.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitAiJsonViewClassStyles? Styles { get; set; }

    /// <summary>
    /// The JSON value to render. Nothing is rendered inside the view while it is null.
    /// </summary>
    [Parameter] public JsonElement? Value { get; set; }



    protected override string RootElementClass => "bit-aijsv";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        if (ReferenceEquals(_classes.For, Classes) is false)
        {
            _classes = PartClasses.Of(Classes);
        }

        base.OnParametersSet();
    }

    // A tree in a finished tool call or result keeps its value, but every render of the view hosting it hands it a
    // parameter pass - a JsonElement parameter always counts as changed - which drew every node of it again (A10.4 of
    // docs/plans/Performance/06-ai.md). It is drawn again only when something it draws from changed: another element, a
    // toggle, how much of a tree starts open, the class and style parts, a params cascade, or a parameter, attribute or
    // option of the base.
    protected override bool ShouldRender() => base.ShouldRender() && (CurrentInputs() != _renderedFrom || _toggles != _drawnToggles ||
                                                                      (Value is { } value && _drawnValue.Matches(value) is false) || DrawnBaseChanged());

    private RenderInputs CurrentInputs() => new(Value.HasValue, DefaultExpandDepth, LargeContainerSize, Classes, Styles, CascadingParameters);

    // Called as each render starts, the first included, which ShouldRender is not asked about.
    private void NoteRenderInputs()
    {
        _renderedFrom = CurrentInputs();
        _drawnToggles = _toggles;

        if (Value is { } value)
        {
            _drawnValue.Remember(value);
        }

        NoteDrawnBase();
    }

    // The class and style parts and the cascade are compared as references; the value by its element (BitAiBuiltFrom),
    // the parameters of the base and the options are BitAiComponentBase's (DrawnBaseChanged).
    private readonly record struct RenderInputs(bool HasValue, int DefaultExpandDepth, int LargeContainerSize,
                                                object? Classes, object? Styles, object? CascadingParameters);



    private void BuildRoot(RenderTreeBuilder builder)
    {
        if (Value is not { } value) return;

        _root ??= new Node(this, null, null, "$", 0);

        if (_rootFrom.Matches(value) is false)
        {
            _rootFrom.Remember(value);
            _root.Read(value);
        }

        BuildNode(builder, _root);
    }

    // One node of the tree: a container is a row whose button toggles it - the chevron, its key and its opening brace,
    // or the brace with its entry count while it is collapsed - then its entries, indented as a group, and the row of
    // its closing brace; a scalar is a single row. The whole head of a container is the button, so the key is what
    // names the toggle for a screen reader, and aria-expanded is what says whether it is open. A container with no key
    // - the outermost one, an entry of an array - would be named by its brace alone, the same for every one of them,
    // so it is named after where it is (the root, its index) ahead of the brace it shows.
    private void BuildNode(RenderTreeBuilder builder, Node node)
    {
        var classes = _classes;

        switch (node.Kind)
        {
            case JsonValueKind.Object:
            case JsonValueKind.Array:
            {
                var open = IsOpen(node.Path, node.Depth, node.Count);
                var braces = open ? node.OpenBrace : node.CollapsedBraces;
                var disabled = Disabled;

                node.DrawnOpen = open;

                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "style", Styles?.Row);
                builder.AddAttribute(2, "class", classes.Row);

                builder.OpenElement(3, "button");
                builder.AddAttribute(4, "type", "button");
                builder.AddAttribute(5, "style", Styles?.Toggle);
                builder.AddAttribute(6, "class", classes.Toggle);
                builder.AddAttribute(7, "aria-label", node.Label(open, Strings));
                builder.AddAttribute(8, "aria-expanded", open ? "true" : "false");
                builder.AddAttribute(9, "disabled", disabled);
                builder.AddAttribute(10, "aria-disabled", disabled ? "true" : null);
                // The node's own handler, made once with the node, so the diff finds it unchanged and the button keeps
                // its handler from one render to the next. It draws the tree again itself (Toggle).
                builder.AddAttribute(11, "onclick", node.Toggle);

                // A chevron pointing along the reading direction while collapsed (bit-aijsv-tcl), which the stylesheet
                // mirrors in a right-to-left tree, and turned down while open (bit-aijsv-top) - the one glyph of BitNav's, which the
                // core stylesheet always carries. A glyph of the toggle's own rather than a BitIcon, so it takes the
                // color of the text it sits in, the way the brace beside it does.
                builder.OpenElement(12, "i");
                builder.AddAttribute(13, "aria-hidden", "true");
                builder.AddAttribute(14, "style", Styles?.ToggleIcon);
                builder.AddAttribute(15, "class", open ? classes.ToggleIconOpen : classes.ToggleIconCollapsed);
                builder.CloseElement();

                if (node.Key is { } key)
                {
                    builder.OpenElement(16, "span");
                    builder.AddAttribute(17, "style", Styles?.Key);
                    builder.AddAttribute(18, "class", classes.Key);
                    builder.AddContent(19, key);
                    builder.CloseElement();
                    builder.AddContent(20, ": ");
                }

                builder.AddContent(21, braces);
                builder.CloseElement();
                builder.CloseElement();

                if (open)
                {
                    builder.OpenElement(22, "span");
                    builder.AddAttribute(23, "style", Styles?.Group);
                    builder.AddAttribute(24, "class", classes.Group);

                    foreach (var child in node.Children())
                    {
                        builder.OpenRegion(25);
                        BuildNode(builder, child);
                        builder.CloseRegion();
                    }

                    builder.CloseElement();

                    builder.OpenElement(26, "span");
                    builder.AddAttribute(27, "style", Styles?.Row);
                    builder.AddAttribute(28, "class", classes.Row);
                    builder.AddContent(29, node.CloseBrace);
                    builder.CloseElement();
                }

                break;
            }

            default:
            {
                builder.OpenElement(30, "span");
                builder.AddAttribute(31, "style", Styles?.Row);
                builder.AddAttribute(32, "class", classes.Row);

                if (node.Key is { } key)
                {
                    builder.OpenElement(33, "span");
                    builder.AddAttribute(34, "style", Styles?.Key);
                    builder.AddAttribute(35, "class", classes.Key);
                    builder.AddContent(36, key);
                    builder.CloseElement();
                    builder.AddContent(37, ": ");
                }

                var (scalarClass, scalarStyle) = node.Kind switch
                {
                    JsonValueKind.String => (classes.String, Styles?.String),
                    JsonValueKind.Number => (classes.Number, Styles?.Number),
                    JsonValueKind.True or JsonValueKind.False => (classes.Boolean, Styles?.Boolean),
                    _ => (classes.Null, Styles?.Null),
                };

                builder.OpenElement(38, "span");
                builder.AddAttribute(39, "style", scalarStyle);
                builder.AddAttribute(40, "class", scalarClass);
                builder.AddContent(41, node.Scalar);
                builder.CloseElement();

                builder.CloseElement();
                break;
            }
        }
    }

    private bool IsOpen(string path, int depth, int count)
    {
        if (_collapsed.Contains(path)) return false;
        if (_expanded.Contains(path)) return true;

        return depth < DefaultExpandDepth && count <= LargeContainerSize;
    }

    private void Toggle(Node node)
    {
        if (Disabled) return;

        var path = node.Path;

        if (node.DrawnOpen)
        {
            _expanded.Remove(path);
            _collapsed.Add(path);
        }
        else
        {
            _collapsed.Remove(path);
            _expanded.Add(path);
        }

        _toggles++;
        StateHasChanged();
    }

    // A key or a string drawn the way JSON writes it: between quotes, with a quote, a backslash and a control character
    // escaped, so a value holding a quote still reads as one string and a line break in it does not break its row. What
    // else it holds - letters of any script included - is drawn as itself rather than as the \u escapes a serializer
    // writes for it.
    private static string Quote(string? text)
    {
        var builder = new System.Text.StringBuilder((text?.Length ?? 0) + 2);
        builder.Append('"');

        foreach (var c in text ?? string.Empty)
        {
            switch (c)
            {
                case '"': builder.Append("\\\""); break;
                case '\\': builder.Append("\\\\"); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                case '\b': builder.Append("\\b"); break;
                case '\f': builder.Append("\\f"); break;
                default:
                    // The other control characters, and the line and paragraph separators that break a row the way a
                    // line feed does.
                    if (char.IsControl(c) || c is (char)0x2028 or (char)0x2029)
                    {
                        builder.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(c);
                    }
                    break;
            }
        }

        return builder.Append('"').ToString();
    }

    private static string Join(string own, string? custom) => custom.HasValue() ? $"{own} {custom}" : own;



    // The classes of the parts for one set of custom classes.
    private sealed record PartClasses(BitAiJsonViewClassStyles? For, string Row, string Toggle, string ToggleIconOpen, string ToggleIconCollapsed,
                                      string Key, string Group, string String, string Number, string Boolean, string Null)
    {
        public static PartClasses Of(BitAiJsonViewClassStyles? classes) => new(
            classes,
            Join("bit-aijsv-row", classes?.Row),
            Join("bit-aijsv-tgl", classes?.Toggle),
            Join("bit-aijsv-tic bit-aijsv-top bit-icon bit-icon--ChevronRight", classes?.ToggleIcon),
            Join("bit-aijsv-tic bit-aijsv-tcl bit-icon bit-icon--ChevronRight", classes?.ToggleIcon),
            Join("bit-aijsv-key", classes?.Key),
            Join("bit-aijsv-grp", classes?.Group),
            Join("bit-aijsv-str", classes?.String),
            Join("bit-aijsv-num", classes?.Number),
            Join("bit-aijsv-bln", classes?.Boolean),
            Join("bit-aijsv-nul", classes?.Null));
    }

    // One node of the tree, kept from one render to the next with what drawing it takes that does not change while its
    // element does not: its path, its key as JSON writes it, its entry count, its collapsed braces, its scalar as drawn,
    // its entries and its toggle's handler. A value streamed in is a new element on every frame, so the node reads its new
    // element (Read) and its entries are read again when it is next drawn open; an entry at the place, and with the name,
    // of one read from the element before keeps its node - its path, key and handler - and reads its new element in turn.
    private sealed class Node
    {
        private readonly BitAiJsonView _view;
        private List<Node> _children = [];
        private List<Node> _nextChildren = [];
        private bool _childrenRead;
        private string? _scalar;
        private string? _scalarString;
        private string? _collapsedBraces;
        private string? _labelOpen;
        private string? _labelCollapsed;
        private BitAiStrings? _labelStrings;

        public Node(BitAiJsonView view, string? name, int? index, string path, int depth)
        {
            _view = view;
            Name = name;
            Key = name is null ? null : Quote(name);
            Index = index;
            Path = path;
            Depth = depth;
            Toggle = () => view.Toggle(this);
        }

        public string? Name { get; }

        public string? Key { get; }

        public int? Index { get; }

        public string Path { get; }

        public int Depth { get; }

        public Action Toggle { get; }

        // Whether the node was drawn open, which its toggle turns around.
        public bool DrawnOpen { get; set; }

        public JsonValueKind Kind { get; private set; }

        public int Count { get; private set; }

        private JsonElement Element { get; set; }

        public string OpenBrace => Kind is JsonValueKind.Object ? "{" : "[";

        public string CloseBrace => Kind is JsonValueKind.Object ? "}" : "]";

        public string CollapsedBraces => _collapsedBraces ??= Kind is JsonValueKind.Object ? $"{{ {Count} }}" : $"[ {Count} ]";

        // A number or a boolean as the JSON it was written as: JsonElement.ToString() spells true as "True".
        public string Scalar => _scalar ??= Kind switch
        {
            JsonValueKind.String => Quote(_scalarString = Element.GetString()),
            JsonValueKind.Null or JsonValueKind.Undefined => "null",
            _ => Element.GetRawText(),
        };

        public void Read(JsonElement element)
        {
            var kind = element.ValueKind;
            var count = kind switch
            {
                JsonValueKind.Object => CountProperties(element),
                JsonValueKind.Array => element.GetArrayLength(),
                _ => 0,
            };

            if (kind != Kind || count != Count)
            {
                _collapsedBraces = null;
                _labelOpen = _labelCollapsed = null;
            }

            // A string streamed in grows at its end, but the ones before it keep their text, so their quoted text is kept.
            if (kind is not JsonValueKind.String || Kind is not JsonValueKind.String || _scalarString is null || element.ValueEquals(_scalarString) is false)
            {
                _scalar = null;
                _scalarString = null;
            }

            Element = element;
            Kind = kind;
            Count = count;
            _childrenRead = false;
        }

        // A container with no key - the root, an entry of an array - is named after where it is ahead of its braces; one
        // with a key is named by its head as it reads.
        public string? Label(bool open, BitAiStrings strings)
        {
            if (Name is not null) return null;

            if (ReferenceEquals(strings, _labelStrings) is false)
            {
                _labelStrings = strings;
                _labelOpen = _labelCollapsed = null;
            }

            return open ? _labelOpen ??= Make(OpenBrace) : _labelCollapsed ??= Make(CollapsedBraces);

            string Make(string braces) => $"{(Index is { } i ? strings.JsonArrayItem(i) : strings.JsonRoot)} {braces}";
        }

        public List<Node> Children()
        {
            if (_childrenRead) return _children;

            _childrenRead = true;

            var previous = _children;
            var next = _nextChildren;
            var position = 0;

            next.Clear();

            if (Kind is JsonValueKind.Object)
            {
                foreach (var property in Element.EnumerateObject())
                {
                    var node = position < previous.Count && previous[position].Name is { } name && property.NameEquals(name)
                        ? previous[position]
                        : new Node(_view, property.Name, null, $"{Path}.{property.Name.Length}:{property.Name}", Depth + 1);

                    node.Read(property.Value);
                    next.Add(node);
                    position++;
                }
            }
            else if (Kind is JsonValueKind.Array)
            {
                foreach (var item in Element.EnumerateArray())
                {
                    var node = position < previous.Count && previous[position].Index == position
                        ? previous[position]
                        : new Node(_view, null, position, $"{Path}[{position}]", Depth + 1);

                    node.Read(item);
                    next.Add(node);
                    position++;
                }
            }

            previous.Clear();
            _nextChildren = previous;
            _children = next;

            return next;
        }

        // Counted by hand, as Enumerable.Count() would box the enumerator.
        private static int CountProperties(JsonElement element)
        {
            var count = 0;

            foreach (var _ in element.EnumerateObject())
            {
                count++;
            }

            return count;
        }
    }
}
