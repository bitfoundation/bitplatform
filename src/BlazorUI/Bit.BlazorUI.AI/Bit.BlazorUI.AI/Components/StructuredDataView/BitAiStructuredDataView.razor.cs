using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// BitAiStructuredDataView renders structured model output: by whatever renderer the app registered for its schema,
/// and otherwise by a default that reads the shape of the value.
/// </summary>
/// <remarks>
/// An array of objects becomes a <see cref="BitAiDataTable"/>, an object a list of labelled values, and anything else
/// a <see cref="BitAiJsonView"/>. All three cope with a partial payload, because the value is re-parsed leniently on
/// every delta and fields fill in as they arrive; while nothing has arrived yet a streaming part shows a
/// <see cref="BitAiThinkingIndicator"/>. A renderer registered with <see cref="BitAiRendererRegistry.RegisterStructured"/>
/// runs inside a <see cref="BitAiRendererBoundary"/>, so one that throws does not take the response down with it.
/// </remarks>
public partial class BitAiStructuredDataView : BitAiComponentBase
{
    private RenderFragment? _custom;
    // The message a registered renderer is handed while the view is given none, made once so the renderer sees the same
    // one on every render rather than a new id each time.
    private BitAiMessage? _fallbackMessage;
    // What the value was read as, once per element rather than on every render: whether an array is a table, and the
    // entries of an object with their labels. The value is a new element on every frame of a stream, so an entry is kept
    // from the element before while its name is the one at its place, and its label is not worked out again.
    private BitAiBuiltFrom _readFrom;
    private bool _tabular;
    private List<Entry> _entries = [];
    private List<Entry> _nextEntries = [];





    /// <summary>
    /// Gets or sets the cascading parameters for the structured data view component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple structured data view
    /// components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiStructuredDataViewParams.ParamName)]
    public BitAiStructuredDataViewParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the structured data view.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiStructuredDataViewClassStyles? Classes { get; set; }

    /// <summary>
    /// The message the part belongs to, handed to a registered structured renderer.
    /// </summary>
    [Parameter] public BitAiMessage? Message { get; set; }

    /// <summary>
    /// The structured part to render.
    /// </summary>
    [Parameter] public BitAiStructuredDataPart? Part { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the structured data view.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitAiStructuredDataViewClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-aisdv";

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

        _custom = Part is null
            ? null
            : Renderers.FindStructured(Part.SchemaName)
                       ?.Invoke(new BitAiStructuredDataContext(Part, Message ?? (_fallbackMessage ??= new(BitAiRole.Assistant))));

        base.OnParametersSet();
    }



    /// <summary>
    /// Turns a JSON property name into something a person would write on a label: "firstName" becomes "First Name" and
    /// "first_name" becomes "First name".
    /// </summary>
    /// <remarks>
    /// Only the first letter is capitalised; every other letter keeps its case. An underscore or a hyphen becomes a space,
    /// and an upper-case letter that does not follow another one starts a new word.
    /// </remarks>
    /// <param name="name">The property name.</param>
    /// <returns>The label.</returns>
    internal static string Humanize(string name)
    {
        if (name.Length == 0) return name;

        var builder = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (c is '_' or '-')
            {
                builder.Append(' ');
                continue;
            }

            if (i > 0 && char.IsUpper(c) && char.IsUpper(name[i - 1]) is false) builder.Append(' ');
            builder.Append(i == 0 ? char.ToUpperInvariant(c) : c);
        }

        return builder.ToString();
    }

    // Reads the value the view is about to draw, unless it is the element read last.
    private void Read(JsonElement value)
    {
        if (_readFrom.Matches(value)) return;

        _readFrom.Remember(value);
        _tabular = value.ValueKind is JsonValueKind.Array && IsTabular(value);

        var previous = _entries;
        var entries = _nextEntries;
        entries.Clear();

        if (value.ValueKind is JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                var index = entries.Count;

                // NameEquals compares the UTF-8 of the name in place, so a kept entry costs no string.
                if (index < previous.Count && property.NameEquals(previous[index].Name))
                {
                    var kept = previous[index];
                    kept.Value = property.Value;
                    entries.Add(kept);
                }
                else
                {
                    var name = property.Name;
                    entries.Add(new Entry(this, name, Humanize(name), property.Value));
                }
            }
        }

        _nextEntries = previous;
        _entries = entries;
    }

    private static bool IsTabular(JsonElement value)
    {
        if (value.GetArrayLength() == 0) return false;

        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind is not JsonValueKind.Object) return false;
        }

        return true;
    }



    // An entry of the key and value list: the property's name, its label, its value in the element read last, and the
    // content drawing that value, made once and reading the value as it is drawn.
    private sealed class Entry(BitAiStructuredDataView view, string name, string label, JsonElement value)
    {
        public string Name { get; } = name;

        public string Label { get; } = label;

        public JsonElement Value { get; set; } = value;

        public RenderFragment Content => field ??= view.RenderScalar(this);
    }
}
